// The "I am a GM" account preference — a visibility seam the browser reads, never a permission
// this server checks. See d1/migrations/0013_gm_flag.sql and docs/guide/browser.md.

import { test } from 'node:test';
import assert from 'node:assert/strict';

import { server, signIn } from './harness.mjs';

test('a fresh account starts with the flag off', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const me = await app.call('/api/me', { cookie });
    assert.equal((await me.json()).isGm, false);
});

test('a signed-in account can tick its own flag on', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const changed = await app.call('/api/me/is-gm',
        { method: 'PUT', cookie, body: { isGm: true } });

    assert.equal(changed.status, 200);
    assert.equal((await changed.json()).isGm, true);

    // Round-trips through the ordinary identity check, not just the response that made the
    // change — a route that answered correctly but wrote nothing would pass the assertion above
    // and fail this one.
    const me = await app.call('/api/me', { cookie });
    assert.equal((await me.json()).isGm, true);
});

test('the flag can be ticked back off', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    await app.call('/api/me/is-gm', { method: 'PUT', cookie, body: { isGm: true } });
    const back = await app.call('/api/me/is-gm', { method: 'PUT', cookie, body: { isGm: false } });

    assert.equal((await back.json()).isGm, false);
});

test('a signed-out caller is refused, and changes nothing', async () => {
    const app = server();
    await signIn(app, 'player@example.test');

    const refused = await app.call('/api/me/is-gm',
        { method: 'PUT', body: { isGm: true } });

    assert.equal(refused.status, 401);

    const stored = app.db.raw
        .prepare('SELECT is_gm FROM users WHERE email = ?').all('player@example.test');
    assert.equal(stored[0].is_gm, 0, 'the refused request changed the row anyway');
});

test('a request from another origin is refused', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const response = await app.call('/api/me/is-gm', {
        method: 'PUT', cookie, body: { isGm: true }, origin: 'https://evil.attacker.test',
    });

    assert.equal(response.status, 403);
});

test('setting one account\'s flag changes only its own row', async () => {
    const app = server();
    const a = await signIn(app, 'a@example.test');
    const b = await signIn(app, 'b@example.test');

    await app.call('/api/me/is-gm', { method: 'PUT', cookie: a.cookie, body: { isGm: true } });

    const bNow = await app.call('/api/me', { cookie: b.cookie });
    assert.equal((await bNow.json()).isGm, false, 'setting one account\'s flag moved another\'s');
});

test('a value that is not a boolean is refused', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const response = await app.call('/api/me/is-gm',
        { method: 'PUT', cookie, body: { isGm: 'yes' } });

    assert.equal(response.status, 400);
});

test('the method is checked', async () => {
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const response = await app.call('/api/me/is-gm', { method: 'GET', cookie });

    assert.equal(response.status, 405);
});

test('this flag adds no server-side permission — a campaign route checks only sign-in', async () => {
    // The whole point of this slice: a flag of false does not stop an account from creating,
    // reading or running a campaign. This is the test that would fail if a later change wired
    // this column into an authorisation check by mistake.
    const app = server();
    const { cookie } = await signIn(app, 'player@example.test');

    const created = await app.call('/api/campaigns/g_0000000000000000000000', {
        method: 'PUT', cookie, body: { label: 'A game', payload: '{"Campaign":{}}' },
    });

    assert.equal(created.status, 204, 'an account with the flag off can still run a campaign');
});
