-- Longest word chosen by the host (issue #36). Brings a database created by an
-- older init-db.sql up to date; a new volume gets all of this from init-db.sql.
-- Safe to run more than once. Run it before deploying the API that needs it
-- (see "Updating" in deploy/README.md).

BEGIN;

ALTER TABLE "gameData"."GameSessions"
    ADD COLUMN IF NOT EXISTS "MaxWordLength" integer NOT NULL DEFAULT 0;

COMMIT;
