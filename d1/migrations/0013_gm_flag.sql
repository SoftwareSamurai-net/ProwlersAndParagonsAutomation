-- The "I am a GM" account preference: a visibility seam, never a permission.
--
-- **This is a UI toggle fed by account state, not a role.** `users.is_gm` decides nothing about
-- what an account may do — every existing owner check, membership check and scoping clause in
-- this file's siblings stays exactly as it is. What it decides is which of the browser's GM-side
-- panels are drawn for the account reading them: the NPC designer, the campaign-creation and
-- settings panel, and the per-campaign roster and approvals screen. A player's own characters,
-- their "Games you are in" list and their ability to join by invite are unaffected whatever this
-- column holds — see `docs/guide/browser.md`.
--
-- **Off by default, ticked by the reader**, the same shape every other preference on this account
-- takes. `0` reads as "not a GM" for a fresh sign-up, which is the honest state: nobody is a GM
-- until they say so.
--
-- **The one exception is the backfill below, and it exists so shipping this does not strand
-- anybody.** An account that already owns a campaign — made before this column existed, when
-- there was no flag to tick — must not lose its GM tools the moment this deploys. Computing "do
-- they own a campaign" at read time was the other option; a one-time backfill was chosen instead
-- because it keeps the read path a single column read rather than a join against `campaigns` on
-- every request that asks who is signed in, and because the two are equivalent at the moment this
-- runs — nobody has unchecked the box yet, because the box did not exist a moment ago. After this
-- migration the flag is the reader's own to turn off; a campaign they already own stays theirs to
-- run either way, by the gate `/api/campaigns` itself still enforces — see the guide for the
-- judgement call that choice makes explicit.
--
-- **No table rebuild.** Not part of a primary key, so SQLite adds it in place — the same shape
-- 0009's `payload_format` and every other single-column addition here has used.
ALTER TABLE users ADD COLUMN is_gm INTEGER NOT NULL DEFAULT 0;

UPDATE users SET is_gm = 1
WHERE id IN (SELECT DISTINCT user_id FROM campaigns);
