// Who somebody is, and how they come to be it.
//
// The whole model is: prove you can read an address, then hold a cookie for a month. There is
// no password to lose, no third-party identity provider, and nothing in the browser that an
// injected script could read.

import { hash } from './crypto.js';
import * as db from './db.js';
import { normaliseEmail } from './email.js';
import { configurationFailure } from './errors.js';
import {
    clearSessionCookie, fail, json, noContent, readJson, sameOrigin, sessionCookie,
    setSessionCookie,
} from './http.js';
import { mayHaveAnAccount } from './invitations.js';
import { mintSignInToken, signInLink } from './tokens.js';

/** A link is good for fifteen minutes. Long enough to walk to another machine; short as a leak. */
export const TOKEN_LIFETIME_MS = 15 * 60 * 1000;

/**
 * An invitation's link is good for three days, not fifteen minutes.
 *
 * <p><b>Longer only here, and deliberately.</b> This token is minted for an address an
 * administrator chose on purpose (`worker/invitations.js`), not one a stranger typed into the
 * public request path — which is unchanged and still `TOKEN_LIFETIME_MS`. A credential that
 * lives in an inbox for three days is a real trade against a shorter one, and it is a trade this
 * deployment can make precisely because every address that gets one has already been vetted by
 * a human before it is ever mailed.</p>
 *
 * <p>It is still the same table and the same single-use guarantee as any other token: `used_at`
 * burns it on first click (`db.spendLoginToken`, reached through this same module's `verify`),
 * and `sweepExpired` prunes an unused one same as any other row — only later.</p>
 */
export const INVITATION_TOKEN_LIFETIME_MS = 3 * 24 * 60 * 60 * 1000;

/** A session lasts a month. Long enough not to be a nuisance, short enough to end by itself. */
export const SESSION_LIFETIME_MS = 30 * 24 * 60 * 60 * 1000;

/** Per address, per hour. Enough for somebody who mistypes and retries; not enough to be a weapon. */
export const LINKS_PER_ADDRESS_PER_HOUR = 5;

/** Per source address, per hour. The limit that stops one machine mailing a thousand people. */
export const LINKS_PER_CLIENT_PER_HOUR = 20;

const HOUR_SECONDS = 60 * 60;

/**
 * Ask for a sign-in link.
 *
 * It answers 204 whether or not anything was sent, and that is deliberate. A reply that
 * distinguished "sent" from "there is no such account" would turn this endpoint into a way of
 * asking whether somebody has an account here, one address at a time. So a refused rate limit,
 * an address with no account, and a link actually in flight are one answer.
 *
 * The one thing that does *not* answer 204 is the mail provider refusing the send: that is this
 * site being broken, and reporting it as success leaves somebody watching an inbox for a
 * message nobody tried to deliver.
 */
export async function requestLink(request, env, deps) {
    if (!sameOrigin(request)) return fail(403, 'This request did not come from this site.');

    const body = await readJson(request);
    const email = normaliseEmail(body?.value?.email);
    if (!email) return fail(400, 'That does not look like an email address.');

    const now = deps.now();
    await db.sweepExpired(env.DB, now);

    const seconds = Math.floor(now / 1000);
    const addressKey = 'email:' + email;
    const clientKey = 'ip:' + clientAddress(request);
    const byAddress = await db.countAttempt(env.DB,
        { key: addressKey, now: seconds, windowSeconds: HOUR_SECONDS });
    const byClient = await db.countAttempt(env.DB,
        { key: clientKey, now: seconds, windowSeconds: HOUR_SECONDS });

    // Silently, for the reason above: a caller must not be able to tell a limit from a send.
    if (byAddress > LINKS_PER_ADDRESS_PER_HOUR || byClient > LINKS_PER_CLIENT_PER_HOUR) {
        return noContent();
    }

    // **The link's domain comes from configuration, and this refuses rather than guessing.**
    // It used to fall back to the origin of the request — which is derived from the host the
    // request arrived on, and `sameOrigin` above checks the *Origin header against that host*
    // rather than validating the host itself. So on a deployment where more than one hostname
    // routes here (a Pages preview alias, a custom domain mid-change), a caller who could
    // influence the effective host got a link minted for it — and the link carries the raw
    // token, because that is the credential. Refusing costs a 500 and a clear message on a
    // misconfigured deployment; guessing costs somebody their account.
    //
    // **Thrown rather than answered here, so it is classified where every other failure is.** It
    // used to return its own 500 with its own sentence, no category and no reference — which made
    // the one failure this site has actually had the only one a visitor could not report and the
    // owner could not find afterwards. `configuration` is the category that must never advise
    // retrying, and this is what it was named for: no amount of trying again sets an environment
    // variable.
    //
    // **Deliberately above the invitation gate, and the two slices that met here disagreed about
    // that.** The gate landed first and was written above this check, on the reasoning that a
    // stranger probing a broken deployment should not be told anything. But the effect is the
    // reverse: with the gate first, a missing `SITE_URL` answers an invited address with a 500
    // and an uninvited one with `204`, which turns every misconfiguration into a way of reading
    // the list one address at a time. `SITE_URL` is a fact about the deployment and has nothing
    // to do with who is asking, so answering it first is what keeps the `configuration` category
    // independent of the address — the same rule the error slice states for account existence,
    // applied to the axis the invitation list added. It is also what the gate's own comment said
    // was worth more: the owner of a broken deployment finds out whichever address he tries.
    if (!env.SITE_URL) {
        throw configurationFailure(
            'SITE_URL is not set, so no sign-in link can be addressed. See docs/ACCOUNTS-SETUP.md.');
    }

    // **An address nobody invited gets the same answer as one that was, and no mail.**
    // This site is not a sign-up: an account is what puts the rulebook's own text on screen, so
    // who may have one is a decision rather than a form. The answer is `204` either way for the
    // same reason a rate-limited request is — anything else makes this endpoint a way of asking
    // who is on the list, one address at a time.
    //
    // **What this does not hide is time, and one thing louder than time.** An invited address
    // waits on a call to the mail provider and an uninvited one returns immediately, so somebody
    // willing to measure can still tell them apart; and while the provider is refusing every
    // send, an invited address gets a 500 where an uninvited one still gets `204`. Closing
    // either would mean attempting a send for addresses nobody invited, or padding every refusal
    // to the length of one — which trades a real defence, the list itself, for the appearance of
    // one. Recorded rather than fixed. What *is* fixed is the case above, because a deployment
    // setting is not a fact about the address and never needed to be behind the gate.
    if (!await mayHaveAnAccount(env, email)) return noContent();

    const token = await mintSignInToken(env, deps, { email, now, lifetimeMs: TOKEN_LIFETIME_MS });

    try {
        await deps.sendSignInLink(env, { to: email, link: signInLink(env, token) });
    } catch (error) {
        // **A send that failed has to give the attempt back, or the failure stops being
        // reported.** The two answers this endpoint gives are deliberately indistinguishable:
        // rate limited and sent are both 204, so that nobody can ask it whether an address has
        // an account here. That is right, and it is also what turns a broken mail provider into
        // a lie — five refusals spend the allowance, and every try after that answers "a link
        // is on its way" for the rest of the hour while nothing has been sent all day. It is
        // the shape that hides itself: somebody retries *because* nothing arrived, and
        // retrying is what silences the 500 that would have named the fault. It cost this
        // deployment its first sign-in, and neither the mail provider nor Cloudflare had
        // anything to show for it, because by then nothing was being attempted.
        //
        // So an attempt is spent on a message, not on a request. The limit still bounds the
        // mail one address or one machine can cause, because a message that was caused is a
        // message the provider accepted. What it no longer bounds is requests against a
        // provider refusing all of them — which cost a write and a refused API call each, and
        // buy back the only signal there is that something at this end is broken.
        await db.refundAttempt(env.DB, addressKey);
        await db.refundAttempt(env.DB, clientKey);

        throw error;
    }

    return noContent();
}

/**
 * Spend a link and become somebody.
 *
 * Every refusal says the same thing, whether the token was never issued, has expired, or has
 * already been used. There is nothing a legitimate visitor does with the difference, and quite
 * a lot somebody guessing tokens would.
 */
export async function verify(request, env, deps) {
    if (!sameOrigin(request)) return fail(403, 'This request did not come from this site.');

    const body = await readJson(request);
    const token = typeof body?.value?.token === 'string' ? body.value.token : '';
    if (!token) return fail(400, 'No sign-in token was sent.');

    const now = deps.now();
    const email = await db.spendLoginToken(env.DB, { tokenHash: await hash(token), now });
    if (!email) return fail(401, 'That sign-in link is not usable. Ask for another.');

    // **Asked again here, and not only when the link was sent.** A link lasts fifteen minutes,
    // which is long enough for an invitation to be withdrawn in — and the token is spent by the
    // statement above whether or not this passes, so a withdrawn address cannot hold a live link
    // in reserve. The refusal is the same sentence every other one on this route gives.
    if (!await mayHaveAnAccount(env, email)) {
        return fail(401, 'That sign-in link is not usable. Ask for another.');
    }

    const user = await db.upsertUser(env.DB, {
        id: deps.newUserId(),
        email,
        displayName: email.slice(0, email.indexOf('@')),
        now,
    });

    const secret = deps.newSecret();
    await db.createSession(env.DB, {
        idHash: await hash(secret),
        userId: user.id,
        expiresAt: now + SESSION_LIFETIME_MS,
        now,
    });

    return json(identityOf(user), {
        headers: { 'set-cookie': setSessionCookie(secret, SESSION_LIFETIME_MS / 1000) },
    });
}

/** How long a display name may run. Long enough for a real name; short of the length that
 * would break the single-line slot it is shown in — the banner and the account panel, neither
 * of which wraps or truncates. */
export const MAX_DISPLAY_NAME_LENGTH = 60;

/**
 * Change the signed-in account's own name, and nobody else's.
 *
 * <p><b>Scoped by construction, not by a check.</b> `db.setDisplayName` takes the id off the
 * session the caller already authenticated with — there is no address, no id in the body, and
 * no way for this route to name a row other than its own.</p>
 *
 * <p><b>The validation is about the same thing `characters.js`'s label check is about</b>: a
 * name is free text shown in a banner and nowhere it is trusted for anything, so what is
 * refused is a shape this cannot render, not a judgement about what somebody calls themselves.
 * Trimmed, and refused only for not being a string, for carrying a control character (a
 * newline or a tab would corrupt the single line it is shown on), or for outrunning
 * {@link MAX_DISPLAY_NAME_LENGTH} — the "somebody sets a name thousands of characters long"
 * case this exists to close.</p>
 *
 * <p><b>Blank resets to the email's local part rather than being refused.</b> The alternative —
 * storing an empty string — would leave the banner naming nobody while
 * <c>Identity.IsSignedIn</c> still read true, since that only checks the name is not null. A
 * name cleared out should look exactly like one nobody has set yet, which is the same value
 * the first sign-in already writes.</p>
 *
 * <p><b>Uniqueness is deliberately not checked.</b> The name a fresh sign-in gets — the email's
 * own local part — was never unique either, two different addresses can share one, and asking
 * "is this name taken" is the same oracle the invitation list exists to keep this site from
 * answering, applied to names instead of addresses. A name is not an identity here and nothing
 * reads it as proof of one; it is what the banner calls somebody, and it says so beside the
 * account it belongs to, never beside anybody else's.</p>
 */
export async function setDisplayName(request, env, deps, user) {
    if (!sameOrigin(request)) return fail(403, 'This request did not come from this site.');

    const body = await readJson(request);
    if (!body) return fail(400, 'That request is too large or is not JSON.');

    const submitted = body.value?.displayName;
    if (typeof submitted !== 'string') return fail(400, 'That is not a name this can store.');

    const trimmed = submitted.trim();

    // eslint-disable-next-line no-control-regex -- deliberately matching control characters
    if (/[\x00-\x1f\x7f]/.test(trimmed)) {
        return fail(400, 'That name has a character this cannot store.');
    }
    if (trimmed.length > MAX_DISPLAY_NAME_LENGTH) return fail(400, 'That name is too long.');

    const displayName = trimmed.length > 0 ? trimmed : user.email.slice(0, user.email.indexOf('@'));

    await db.setDisplayName(env.DB, { userId: user.id, displayName });

    return json(identityOf({ id: user.id, display_name: displayName, is_gm: user.is_gm }));
}

/**
 * Change the signed-in account's own "I am a GM" preference, and nobody else's.
 *
 * <p><b>A visibility seam, not a permission.</b> This flag decides nothing about what an
 * account may do — every owner check and membership check elsewhere in this server is unchanged.
 * All it does is tell the browser which of its GM-side panels to draw for the account reading
 * them: the NPC designer, campaign creation and settings, and a campaign's roster and approvals.
 * See `d1/migrations/0013_gm_flag.sql` and `docs/guide/browser.md`.</p>
 *
 * <p><b>Off by default and ticked by the reader themselves</b> — anybody may tick it for their
 * own account; there is nothing here to authorise beyond being signed in. The one exception is
 * the migration's one-time backfill for accounts that already owned a campaign, so shipping this
 * does not strand an existing GM without their own tools.</p>
 *
 * <p>Refused only for a shape this cannot store — not a boolean at all — the same spirit as
 * {@link setDisplayName}'s refusal of a shape it cannot render.</p>
 */
export async function setIsGm(request, env, deps, user) {
    if (!sameOrigin(request)) return fail(403, 'This request did not come from this site.');

    const body = await readJson(request);
    if (!body) return fail(400, 'That request is too large or is not JSON.');

    const submitted = body.value?.isGm;
    if (typeof submitted !== 'boolean') return fail(400, 'That is not a value this can store.');

    await db.setIsGm(env.DB, { userId: user.id, isGm: submitted });

    return json(identityOf({ id: user.id, display_name: user.display_name, is_gm: submitted }));
}

/**
 * Who the caller is, or 401.
 *
 * 401 is the ordinary answer for a visitor with no account, not an error condition — the front
 * end reads it as "anonymous" and carries on. Nothing about it is worth logging.
 */
export async function me(request, env, deps) {
    const user = await currentUser(request, env, deps);

    return user ? json(identityOf(user)) : fail(401, 'Nobody is signed in.');
}

/**
 * Stop being signed in.
 *
 * The row goes as well as the cookie. Clearing only the cookie leaves a live session behind for
 * anybody who copied it, which makes signing out a gesture rather than an act.
 */
export async function signOut(request, env, deps) {
    if (!sameOrigin(request)) return fail(403, 'This request did not come from this site.');

    const secret = sessionCookie(request);
    if (secret) await db.deleteSession(env.DB, await hash(secret));

    return noContent({ 'set-cookie': clearSessionCookie() });
}

/**
 * The signed-in user behind a request, or null.
 *
 * Shared by every endpoint that needs one, so there is one answer to "who is this" rather than
 * one per route. A route that forgets to call it is a route with no authentication at all,
 * which is why the router hands the user to the endpoints that need one instead of letting
 * each fetch its own.
 */
export async function currentUser(request, env, deps) {
    const secret = sessionCookie(request);
    if (!secret) return null;

    return await db.sessionUser(env.DB, { idHash: await hash(secret), now: deps.now() });
}

/**
 * What the browser is told about somebody.
 *
 * A key and a name, and nothing else. It matches `Identity` on the other side of the wire
 * exactly, and the omissions are the design: no claims, no token, no expiry, no email. An
 * address on this response would end up in every log the front end's host keeps, for no feature.
 */
function identityOf(user) {
    return { key: user.id, displayName: user.display_name, isGm: Boolean(user.is_gm) };
}

/**
 * Who is asking, for rate-limiting purposes only.
 *
 * `CF-Connecting-IP` is set by Cloudflare's own edge and cannot be written by the client behind
 * it — unlike `X-Forwarded-For`, which is a header anybody may send and which is therefore not
 * consulted. An unknown source counts as one bucket rather than none: no header must not mean
 * no limit.
 */
function clientAddress(request) {
    return request.headers.get('cf-connecting-ip') || 'unknown';
}
