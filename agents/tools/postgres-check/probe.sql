-- What PostgreSQL does with the SQL SFE needs (agents/docs/development/postgres.md). Run by run.sh on each version.
\set ON_ERROR_STOP 0
\pset pager off
\timing off
SELECT version();

-- Case-insensitive, accent-sensitive, like SQL Server's default collation (Latin1_General_CI_AS).
CREATE COLLATION sfe_nocase (provider = icu, locale = 'und-u-ks-level2', deterministic = false);

CREATE TABLE files (
    id bigserial PRIMARY KEY,
    full_name varchar(260) COLLATE sfe_nocase NOT NULL,
    name varchar(260) COLLATE sfe_nocase NOT NULL,
    name_plain varchar(260) NOT NULL,
    name_key varchar(400) COLLATE "C",
    width int, height int,
    pixels bigint GENERATED ALWAYS AS (CAST(width AS bigint) * height) STORED,
    written timestamp without time zone
);

\echo '== 1. unique index on a nondeterministic column: A.JPG after a.jpg must fail'
CREATE UNIQUE INDEX ix_full_name ON files (full_name);
INSERT INTO files (full_name, name, name_plain) VALUES ('Photos/a.jpg', 'a.jpg', 'a.jpg');
INSERT INTO files (full_name, name, name_plain) VALUES ('PHOTOS/A.JPG', 'A.JPG', 'A.JPG');
\echo '   accents differ: must succeed'
INSERT INTO files (full_name, name, name_plain) VALUES ('Photos/é.jpg', 'é.jpg', 'é.jpg');
SELECT count(*) AS equal_ignoring_case FROM files WHERE full_name = 'photos/A.jpg';

\echo '== 2. LIKE on a nondeterministic column (an error before 18)'
SELECT count(*) AS like_ci FROM files WHERE name LIKE '%A.J%';
\echo '   ILIKE on it'
SELECT count(*) AS ilike_ci FROM files WHERE name ILIKE '%A.J%';
\echo '   LIKE on it with COLLATE "default" (case-sensitive) and ILIKE with it'
SELECT count(*) AS like_default FROM files WHERE name COLLATE "default" LIKE '%A.J%';
SELECT count(*) AS ilike_default FROM files WHERE name COLLATE "default" ILIKE '%A.J%';
\echo '   ILIKE with an escape character'
SELECT count(*) AS ilike_escape FROM files WHERE name COLLATE "default" ILIKE '%a\_%' ESCAPE '\';

\echo '== 3. virtual generated column (18 only), and an index on it'
CREATE TABLE virt (w int, h int, p bigint GENERATED ALWAYS AS (CAST(w AS bigint) * h) VIRTUAL);
CREATE INDEX ix_virt ON virt (p);
ALTER TABLE files ADD COLUMN pixels2 bigint GENERATED ALWAYS AS (CAST(width AS bigint) * height) STORED;

\echo '== 4. 1,000,000 rows'
TRUNCATE files;
INSERT INTO files (full_name, name, name_plain, name_key, width, height, written)
SELECT 'Folder ' || (i % 1000) || '/Sub/File ' || i || CASE WHEN i % 3 = 0 THEN '.JPG' ELSE '.mp4' END,
       'File ' || i || CASE WHEN i % 3 = 0 THEN '.JPG' ELSE '.mp4' END,
       'File ' || i || CASE WHEN i % 3 = 0 THEN '.JPG' ELSE '.mp4' END,
       md5(i::text), i % 4000, i % 3000, now()::timestamp
FROM generate_series(1, 1000000) i;
CREATE INDEX ix_name ON files (name);
CREATE INDEX ix_name_plain ON files (name_plain);
CREATE INDEX ix_name_lower ON files (lower(name_plain));
CREATE INDEX ix_name_key ON files (name_key);
CREATE INDEX ix_pixels ON files (pixels);
ANALYZE files;
\timing on
\echo '   contains-search, LIKE on the nondeterministic column'
SELECT count(*) FROM files WHERE name LIKE '%le 12345%';
\echo '   contains-search, ILIKE on it as "default"'
SELECT count(*) FROM files WHERE name COLLATE "default" ILIKE '%le 12345%';
\echo '   contains-search, ILIKE on a deterministic column'
SELECT count(*) FROM files WHERE name_plain ILIKE '%le 12345%';
\echo '   contains-search, lower() LIKE lower() on a deterministic column'
SELECT count(*) FROM files WHERE lower(name_plain) LIKE lower('%le 12345%');
\echo '   equality on the nondeterministic column (index)'
SELECT count(*) FROM files WHERE name = 'file 12345.mp4';
EXPLAIN (COSTS OFF) SELECT * FROM files WHERE name = 'file 12345.mp4';
\echo '   prefix as a range on the nondeterministic column (a folder and below)'
SELECT count(*) FROM files WHERE full_name >= 'folder 7/' AND full_name < 'folder 70';
SELECT count(*) AS expected FROM files WHERE lower(full_name COLLATE "default") LIKE 'folder 7/%';
EXPLAIN (COSTS OFF) SELECT * FROM files WHERE full_name >= 'folder 7/' AND full_name < 'folder 70';
\echo '   prefix as LIKE on the nondeterministic column (18)'
SELECT count(*) FROM files WHERE full_name LIKE 'folder 7/%';
EXPLAIN (COSTS OFF) SELECT * FROM files WHERE full_name LIKE 'folder 7/%';
\echo '   order by the binary key (C), keyset page'
EXPLAIN (COSTS OFF) SELECT id FROM files WHERE name_key > '8' ORDER BY name_key LIMIT 100;
\echo '   order by pixels (stored, indexed)'
EXPLAIN (COSTS OFF) SELECT id FROM files ORDER BY pixels DESC LIMIT 100;
\timing off

\echo '== 5. ICU order of / and 0 around a prefix, with odd characters'
SELECT s, s >= 'a/' COLLATE sfe_nocase AND s < 'a0' COLLATE sfe_nocase AS in_range
FROM (VALUES ('a/b'), ('A/-'), ('a/ '), ('a/~'), ('a/0'), ('a/é'), ('a-b'), ('a.b'), ('a b'), ('a0'), ('ab'),
             ('a/' || chr(8203)), ('a' || chr(8203) || '/b')) v(s);

\echo '== 6. sizes'
SELECT pg_size_pretty(pg_relation_size('ix_name')) AS ix_name, pg_size_pretty(pg_relation_size('ix_name_plain'))
    AS ix_name_plain, pg_size_pretty(pg_total_relation_size('files')) AS total;

\echo '== 7. citext (lower() with the database collation) instead of an ICU collation'
CREATE EXTENSION IF NOT EXISTS citext;
SELECT datcollate, datlocprovider FROM pg_database WHERE datname = current_database();
CREATE TABLE cit (n citext UNIQUE);
INSERT INTO cit VALUES ('a.jpg');
INSERT INTO cit VALUES ('A.JPG');
\echo '   a zero-width space: two names for citext; and for the ICU collation?'
INSERT INTO cit VALUES ('a.jpg' || chr(8203));
SELECT ('a' COLLATE sfe_nocase = 'a' || chr(8203)) AS icu_zwsp_equal, ('a'::citext = ('a' || chr(8203))::citext) AS citext_zwsp_equal;
\echo '   fullwidth A and A (SQL Server CI_AS: equal, width-insensitive)'
SELECT ('A' COLLATE sfe_nocase = chr(65313)) AS icu_width_equal, ('A'::citext = chr(65313)::citext) AS citext_width_equal;
\echo '   É and é (SQLite NOCASE: different, ASCII only)'
SELECT ('É' COLLATE sfe_nocase = 'é') AS icu, ('É'::citext = 'é'::citext) AS citext;
ALTER TABLE files ADD COLUMN name_cit citext;
UPDATE files SET name_cit = name_plain;
CREATE INDEX ix_name_cit ON files (name_cit);
ANALYZE files;
\timing on
\echo '   contains-search, LIKE on citext'
SELECT count(*) FROM files WHERE name_cit LIKE '%le 12345%';
\echo '   equality on citext (index)'
SELECT count(*) FROM files WHERE name_cit = 'FILE 12346.MP4';
\timing off
\echo '   punctuation in the database collation: is a/x between a/ and a0?'
SELECT 'a/x' >= 'a/' AND 'a/x' < 'a0' AS in_range_db_collation;

\echo '== 8. search under the deterministic ICU collation (case folding not tied to the database locale)'
\timing on
SELECT count(*) FROM files WHERE name COLLATE "und-x-icu" ILIKE '%LE 12345%';
\timing off
SELECT ('ÉTÉ' COLLATE "und-x-icu" ILIKE 'été') AS icu_ilike, ('ÉTÉ' COLLATE "C" ILIKE 'été') AS c_ilike;
