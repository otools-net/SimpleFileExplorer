## q=
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=episode
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=episode -10, photo
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE (("f"."Name" LIKE @pattern ESCAPE '\' AND "f"."Name" NOT LIKE @pattern3 ESCAPE '\') OR "f"."Name" LIKE @pattern5 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE (("f"."Name" LIKE @pattern ESCAPE '\' AND "f"."Name" NOT LIKE @pattern3 ESCAPE '\') OR "f"."Name" LIKE @pattern5 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=*media/ep
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."FullName" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."FullName" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=e:mkv s:>100kb
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Size" > @bytes AND "f"."Extension" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Size" > @bytes AND "f"."Extension" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-e:txt -s:<1kb
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Size" >= @bytes AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Size" >= @bytes AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=w:>=1000 h:<2000 r:1920x1080
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Width" > 0 AND "f"."Width" >= @pixels AND "f"."Height" > 0 AND "f"."Height" < @pixels1 AND "f"."Width" > 0 AND "f"."Width" = @pixels2 AND "f"."Height" > 0 AND "f"."Height" = @pixels3 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Width" > 0 AND "f"."Width" >= @pixels AND "f"."Height" > 0 AND "f"."Height" < @pixels1 AND "f"."Width" > 0 AND "f"."Width" = @pixels2 AND "f"."Height" > 0 AND "f"."Height" = @pixels3 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-w:1920 r:hr
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" >= @pixels AND "f"."Height" >= @pixels) OR (("f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\') AND "f"."Width" >= @pixels62 AND "f"."Height" >= @pixels62)) AND (CASE
        WHEN "f"."Width" > 0 THEN 0
        ELSE 1
    END OR "f"."Width" <> @pixels64 OR "f"."Width" IS NULL) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" >= @pixels AND "f"."Height" >= @pixels) OR (("f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\') AND "f"."Width" >= @pixels62 AND "f"."Height" >= @pixels62)) AND (CASE
        WHEN "f"."Width" > 0 THEN 0
        ELSE 1
    END OR "f"."Width" <> @pixels64 OR "f"."Width" IS NULL) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=r:lr
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" > 0 AND "f"."Height" > 0 AND ("f"."Width" < @pixels OR "f"."Height" < @pixels)) OR (("f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\') AND "f"."Width" > 0 AND "f"."Height" > 0 AND ("f"."Width" < @pixels62 OR "f"."Height" < @pixels62))) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" > 0 AND "f"."Height" > 0 AND ("f"."Width" < @pixels OR "f"."Height" < @pixels)) OR (("f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\') AND "f"."Width" > 0 AND "f"."Height" > 0 AND ("f"."Width" < @pixels62 OR "f"."Height" < @pixels62))) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=d:>10m -d:<1h
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Duration" > 0.0 AND "f"."Duration" > @seconds AND (CASE
        WHEN "f"."Duration" > 0.0 THEN 0
        ELSE 1
    END OR CASE
        WHEN "f"."Duration" < @seconds1 THEN 0
        ELSE 1
    END) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Duration" > 0.0 AND "f"."Duration" > @seconds AND (CASE
        WHEN "f"."Duration" > 0.0 THEN 0
        ELSE 1
    END OR CASE
        WHEN "f"."Duration" < @seconds1 THEN 0
        ELSE 1
    END) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=type:video,type:audio
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\' OR "f"."Extension" LIKE @pattern37 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\' OR "f"."Extension" LIKE @pattern37 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=type:other
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern23 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern25 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern27 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern29 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern31 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern33 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern35 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern37 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern39 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern41 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern43 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern45 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern47 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern49 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern51 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern53 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern55 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern57 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern59 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern61 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern63 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern65 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern67 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern69 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern71 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern73 ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern23 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern25 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern27 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern29 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern31 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern33 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern35 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern37 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern39 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern41 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern43 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern45 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern47 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern49 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern51 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern53 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern55 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern57 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern59 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern61 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern63 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern65 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern67 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern69 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern71 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern73 ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=t:Cat
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "t"."TagId", "t"."LastSearchedAt", "t"."LastViewedAt"
FROM "TagActivity" AS "t"
WHERE "t"."TagId" = @ids1
;
SELECT "t"."Id"
FROM "TagDefinitions" AS "t"
WHERE "t"."Id" = @ids1
;
INSERT INTO "TagActivity" ("TagId", "LastSearchedAt", "LastViewedAt")
VALUES (@p0, @p1, @p2);
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids1) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f2"
;
SELECT "f3"."FullName", "f3"."Name", "f3"."Extension", "f3"."Size", "f3"."LastWriteTime", "f3"."Width", "f3"."Height", "f3"."Duration", "f3"."Pixels", "f3"."Rating", "f3"."TakenAt", "f3"."MusicTagsVersion", "f3"."TrackTitle", "f3"."Artist", "f3"."AlbumArtist", "f3"."Album", "f3"."TrackNumber", "f3"."DiscNumber", "f3"."ReleaseYear", "f3"."Genre", "f3"."Id", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids1) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f3"
LEFT JOIN "FileTags" AS "f2" ON "f3"."Id" = "f2"."FileId"
ORDER BY "f3"."FullName", "f3"."Id", "f2"."FileId"
;

## q=-t:Cat t:Vacation
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "t"."TagId", "t"."LastSearchedAt", "t"."LastViewedAt"
FROM "TagActivity" AS "t"
WHERE "t"."TagId" = @ids1
;
SELECT "t"."Id"
FROM "TagDefinitions" AS "t"
WHERE "t"."Id" = @ids1
;
INSERT INTO "TagActivity" ("TagId", "LastSearchedAt", "LastViewedAt")
VALUES (@p0, @p1, @p2);
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids2) AND EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @ids11) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f2"
        WHERE "f"."Id" = "f2"."FileId" AND "f2"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f3"
;
SELECT "f4"."FullName", "f4"."Name", "f4"."Extension", "f4"."Size", "f4"."LastWriteTime", "f4"."Width", "f4"."Height", "f4"."Duration", "f4"."Pixels", "f4"."Rating", "f4"."TakenAt", "f4"."MusicTagsVersion", "f4"."TrackTitle", "f4"."Artist", "f4"."AlbumArtist", "f4"."Album", "f4"."TrackNumber", "f4"."DiscNumber", "f4"."ReleaseYear", "f4"."Genre", "f4"."Id", "f3"."TagId", "f3"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids2) AND EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @ids11) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f2"
        WHERE "f"."Id" = "f2"."FileId" AND "f2"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f4"
LEFT JOIN "FileTags" AS "f3" ON "f4"."Id" = "f3"."FileId"
ORDER BY "f4"."FullName", "f4"."Id", "f3"."FileId"
;

## q=special:untagged
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId") AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f2"
;
SELECT "f3"."FullName", "f3"."Name", "f3"."Extension", "f3"."Size", "f3"."LastWriteTime", "f3"."Width", "f3"."Height", "f3"."Duration", "f3"."Pixels", "f3"."Rating", "f3"."TakenAt", "f3"."MusicTagsVersion", "f3"."TrackTitle", "f3"."Artist", "f3"."AlbumArtist", "f3"."Album", "f3"."TrackNumber", "f3"."DiscNumber", "f3"."ReleaseYear", "f3"."Genre", "f3"."Id", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId") AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f3"
LEFT JOIN "FileTags" AS "f2" ON "f3"."Id" = "f2"."FileId"
ORDER BY "f3"."FullName", "f3"."Id", "f2"."FileId"
;

## q=t:Archived
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "t"."TagId", "t"."LastSearchedAt", "t"."LastViewedAt"
FROM "TagActivity" AS "t"
WHERE "t"."TagId" = @ids1
;
SELECT "t"."Id"
FROM "TagDefinitions" AS "t"
WHERE "t"."Id" = @ids1
;
INSERT INTO "TagActivity" ("TagId", "LastSearchedAt", "LastViewedAt")
VALUES (@p0, @p1, @p2);
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids1) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @ids1) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=health:temp
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."Name" || "f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern21 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."Name" || "f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Name" || "f"."Extension" LIKE @pattern21 ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-health:temp
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Name" || "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Name" || "f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Name" || "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=health:badext
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."HealthFlags" IS NOT NULL AND "f"."HealthFlags" & @flag <> 0 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."HealthFlags" IS NOT NULL AND "f"."HealthFlags" & @flag <> 0 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-health:badext
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."HealthFlags" IS NULL OR "f"."HealthFlags" & @flag = 0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."HealthFlags" IS NULL OR "f"."HealthFlags" & @flag = 0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=health:broken
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" IS NOT NULL AND "f"."Width" = 0) OR (("f"."Extension" LIKE @pattern37 ESCAPE '\' OR "f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\' OR "f"."Extension" LIKE @pattern63 ESCAPE '\' OR "f"."Extension" LIKE @pattern65 ESCAPE '\' OR "f"."Extension" LIKE @pattern67 ESCAPE '\' OR "f"."Extension" LIKE @pattern69 ESCAPE '\' OR "f"."Extension" LIKE @pattern71 ESCAPE '\' OR "f"."Extension" LIKE @pattern73 ESCAPE '\') AND "f"."Duration" IS NOT NULL AND "f"."Duration" = 0.0)) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ((("f"."Extension" LIKE @pattern ESCAPE '\' OR "f"."Extension" LIKE @pattern3 ESCAPE '\' OR "f"."Extension" LIKE @pattern5 ESCAPE '\' OR "f"."Extension" LIKE @pattern7 ESCAPE '\' OR "f"."Extension" LIKE @pattern9 ESCAPE '\' OR "f"."Extension" LIKE @pattern11 ESCAPE '\' OR "f"."Extension" LIKE @pattern13 ESCAPE '\' OR "f"."Extension" LIKE @pattern15 ESCAPE '\' OR "f"."Extension" LIKE @pattern17 ESCAPE '\' OR "f"."Extension" LIKE @pattern19 ESCAPE '\' OR "f"."Extension" LIKE @pattern21 ESCAPE '\' OR "f"."Extension" LIKE @pattern23 ESCAPE '\' OR "f"."Extension" LIKE @pattern25 ESCAPE '\' OR "f"."Extension" LIKE @pattern27 ESCAPE '\' OR "f"."Extension" LIKE @pattern29 ESCAPE '\' OR "f"."Extension" LIKE @pattern31 ESCAPE '\' OR "f"."Extension" LIKE @pattern33 ESCAPE '\' OR "f"."Extension" LIKE @pattern35 ESCAPE '\') AND "f"."Width" IS NOT NULL AND "f"."Width" = 0) OR (("f"."Extension" LIKE @pattern37 ESCAPE '\' OR "f"."Extension" LIKE @pattern39 ESCAPE '\' OR "f"."Extension" LIKE @pattern41 ESCAPE '\' OR "f"."Extension" LIKE @pattern43 ESCAPE '\' OR "f"."Extension" LIKE @pattern45 ESCAPE '\' OR "f"."Extension" LIKE @pattern47 ESCAPE '\' OR "f"."Extension" LIKE @pattern49 ESCAPE '\' OR "f"."Extension" LIKE @pattern51 ESCAPE '\' OR "f"."Extension" LIKE @pattern53 ESCAPE '\' OR "f"."Extension" LIKE @pattern55 ESCAPE '\' OR "f"."Extension" LIKE @pattern57 ESCAPE '\' OR "f"."Extension" LIKE @pattern59 ESCAPE '\' OR "f"."Extension" LIKE @pattern61 ESCAPE '\' OR "f"."Extension" LIKE @pattern63 ESCAPE '\' OR "f"."Extension" LIKE @pattern65 ESCAPE '\' OR "f"."Extension" LIKE @pattern67 ESCAPE '\' OR "f"."Extension" LIKE @pattern69 ESCAPE '\' OR "f"."Extension" LIKE @pattern71 ESCAPE '\' OR "f"."Extension" LIKE @pattern73 ESCAPE '\') AND "f"."Duration" IS NOT NULL AND "f"."Duration" = 0.0)) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-health:broken
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE (("f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern23 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern25 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern27 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern29 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern31 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern33 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern35 ESCAPE '\') OR "f"."Width" IS NULL OR "f"."Width" <> 0) AND (("f"."Extension" NOT LIKE @pattern37 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern39 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern41 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern43 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern45 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern47 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern49 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern51 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern53 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern55 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern57 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern59 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern61 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern63 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern65 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern67 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern69 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern71 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern73 ESCAPE '\') OR "f"."Duration" IS NULL OR "f"."Duration" <> 0.0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE (("f"."Extension" NOT LIKE @pattern ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern3 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern5 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern7 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern9 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern11 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern13 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern15 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern17 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern19 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern21 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern23 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern25 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern27 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern29 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern31 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern33 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern35 ESCAPE '\') OR "f"."Width" IS NULL OR "f"."Width" <> 0) AND (("f"."Extension" NOT LIKE @pattern37 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern39 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern41 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern43 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern45 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern47 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern49 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern51 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern53 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern55 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern57 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern59 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern61 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern63 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern65 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern67 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern69 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern71 ESCAPE '\' AND "f"."Extension" NOT LIKE @pattern73 ESCAPE '\') OR "f"."Duration" IS NULL OR "f"."Duration" <> 0.0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=health:name
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."HealthFlags" IS NOT NULL AND "f"."HealthFlags" & @flag <> 0 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."HealthFlags" IS NOT NULL AND "f"."HealthFlags" & @flag <> 0 AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-health:name
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."HealthFlags" IS NULL OR "f"."HealthFlags" & @flag = 0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."HealthFlags" IS NULL OR "f"."HealthFlags" & @flag = 0) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=health:good
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=rating:>=4
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Rating" >= @stars AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Rating" >= @stars AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-rating:<3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."Rating" IS NULL OR "f"."Rating" >= @stars) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."Rating" IS NULL OR "f"."Rating" >= @stars) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=rating:none
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Rating" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Rating" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=fav:yes
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE 0
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE 0
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=taken:2024-07
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" >= @start AND "f"."TakenAt" < @end AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" >= @start AND "f"."TakenAt" < @end AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-taken:>=2024
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE CASE
        WHEN "f"."TakenAt" >= @after THEN 0
        ELSE 1
    END AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE CASE
        WHEN "f"."TakenAt" >= @after THEN 0
        ELSE 1
    END AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=taken:<=2020-08-01
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" IS NOT NULL AND "f"."TakenAt" < @before AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" IS NOT NULL AND "f"."TakenAt" < @before AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=taken:2024-07-01..2024-07-31
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" >= @start AND "f"."TakenAt" < @end AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."TakenAt" >= @start AND "f"."TakenAt" < @end AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=camera:"X100V"
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE (("f"."CameraMake" IS NOT NULL AND "f"."CameraMake" LIKE @pattern ESCAPE '\') OR ("f"."CameraModel" IS NOT NULL AND "f"."CameraModel" LIKE @pattern ESCAPE '\')) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE (("f"."CameraMake" IS NOT NULL AND "f"."CameraMake" LIKE @pattern ESCAPE '\') OR ("f"."CameraModel" IS NOT NULL AND "f"."CameraModel" LIKE @pattern ESCAPE '\')) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-camera:"apple iphone"
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."CameraMake" IS NULL OR "f"."CameraMake" NOT LIKE @pattern ESCAPE '\') AND ("f"."CameraModel" IS NULL OR "f"."CameraModel" NOT LIKE @pattern ESCAPE '\') AND ("f"."CameraMake" IS NULL OR "f"."CameraModel" IS NULL OR "f"."CameraMake" || ' ' || "f"."CameraModel" NOT LIKE @pattern ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."CameraMake" IS NULL OR "f"."CameraMake" NOT LIKE @pattern ESCAPE '\') AND ("f"."CameraModel" IS NULL OR "f"."CameraModel" NOT LIKE @pattern ESCAPE '\') AND ("f"."CameraMake" IS NULL OR "f"."CameraModel" IS NULL OR "f"."CameraMake" || ' ' || "f"."CameraModel" NOT LIKE @pattern ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=iso:>3200
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Iso" > @iso AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Iso" > @iso AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-iso:<=100
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."Iso" IS NULL OR "f"."Iso" > @iso) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."Iso" IS NULL OR "f"."Iso" > @iso) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=gps:yes
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Latitude" IS NOT NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Latitude" IS NOT NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-gps:yes
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Latitude" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Latitude" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=artist:"AC/DC"
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE (("f"."Artist" IS NOT NULL AND "f"."Artist" LIKE @pattern ESCAPE '\') OR ("f"."AlbumArtist" IS NOT NULL AND "f"."AlbumArtist" LIKE @pattern ESCAPE '\')) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE (("f"."Artist" IS NOT NULL AND "f"."Artist" LIKE @pattern ESCAPE '\') OR ("f"."AlbumArtist" IS NOT NULL AND "f"."AlbumArtist" LIKE @pattern ESCAPE '\')) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-album:blue
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."Album" IS NULL OR "f"."Album" NOT LIKE @pattern ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."Album" IS NULL OR "f"."Album" NOT LIKE @pattern ESCAPE '\') AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=genre:jazz
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Genre" IS NOT NULL AND "f"."Genre" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Genre" IS NOT NULL AND "f"."Genre" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=year:1990..1999
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."ReleaseYear" >= @first AND "f"."ReleaseYear" <= @last AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."ReleaseYear" >= @first AND "f"."ReleaseYear" <= @last AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=-year:<2000
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."ReleaseYear" IS NULL OR "f"."ReleaseYear" > @before) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."ReleaseYear" IS NULL OR "f"."ReleaseYear" > @before) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## q=desc:beach
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NOT NULL AND "f0"."Text" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "s"
;
SELECT "s"."FullName", "s"."Name", "s"."Extension", "s"."Size", "s"."LastWriteTime", "s"."Width", "s"."Height", "s"."Duration", "s"."Pixels", "s"."Rating", "s"."TakenAt", "s"."MusicTagsVersion", "s"."TrackTitle", "s"."Artist", "s"."AlbumArtist", "s"."Album", "s"."TrackNumber", "s"."DiscNumber", "s"."ReleaseYear", "s"."Genre", "s"."Id", "s"."FileId", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id", "f0"."FileId"
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NOT NULL AND "f0"."Text" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "s"
LEFT JOIN "FileTags" AS "f2" ON "s"."Id" = "f2"."FileId"
ORDER BY "s"."FullName", "s"."Id", "s"."FileId", "f2"."FileId"
;

## q=-desc:"by the sea"
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE ("f0"."FileId" IS NULL OR "f0"."Text" NOT LIKE @pattern ESCAPE '\' OR "f0"."Text" IS NULL) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "s"
;
SELECT "s"."FullName", "s"."Name", "s"."Extension", "s"."Size", "s"."LastWriteTime", "s"."Width", "s"."Height", "s"."Duration", "s"."Pixels", "s"."Rating", "s"."TakenAt", "s"."MusicTagsVersion", "s"."TrackTitle", "s"."Artist", "s"."AlbumArtist", "s"."Album", "s"."TrackNumber", "s"."DiscNumber", "s"."ReleaseYear", "s"."Genre", "s"."Id", "s"."FileId", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id", "f0"."FileId"
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE ("f0"."FileId" IS NULL OR "f0"."Text" NOT LIKE @pattern ESCAPE '\' OR "f0"."Text" IS NULL) AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "s"
LEFT JOIN "FileTags" AS "f2" ON "s"."Id" = "f2"."FileId"
ORDER BY "s"."FullName", "s"."Id", "s"."FileId", "f2"."FileId"
;

## q=desc:yes
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NOT NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "s"
;
SELECT "s"."FullName", "s"."Name", "s"."Extension", "s"."Size", "s"."LastWriteTime", "s"."Width", "s"."Height", "s"."Duration", "s"."Pixels", "s"."Rating", "s"."TakenAt", "s"."MusicTagsVersion", "s"."TrackTitle", "s"."Artist", "s"."AlbumArtist", "s"."Album", "s"."TrackNumber", "s"."DiscNumber", "s"."ReleaseYear", "s"."Genre", "s"."Id", "s"."FileId", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id", "f0"."FileId"
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NOT NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "s"
LEFT JOIN "FileTags" AS "f2" ON "s"."Id" = "f2"."FileId"
ORDER BY "s"."FullName", "s"."Id", "s"."FileId", "f2"."FileId"
;

## q=desc:no
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "s"
;
SELECT "s"."FullName", "s"."Name", "s"."Extension", "s"."Size", "s"."LastWriteTime", "s"."Width", "s"."Height", "s"."Duration", "s"."Pixels", "s"."Rating", "s"."TakenAt", "s"."MusicTagsVersion", "s"."TrackTitle", "s"."Artist", "s"."AlbumArtist", "s"."Album", "s"."TrackNumber", "s"."DiscNumber", "s"."ReleaseYear", "s"."Genre", "s"."Id", "s"."FileId", "f2"."TagId", "f2"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id", "f0"."FileId"
    FROM "Files" AS "f"
    LEFT JOIN "FileNotes" AS "f0" ON "f"."Id" = "f0"."FileId"
    WHERE "f0"."FileId" IS NULL AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f1"
        WHERE "f"."Id" = "f1"."FileId" AND "f1"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "s"
LEFT JOIN "FileTags" AS "f2" ON "s"."Id" = "f2"."FileId"
ORDER BY "s"."FullName", "s"."Id", "s"."FileId", "f2"."FileId"
;

## in Media
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## folder rules
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ((("f"."FullName" LIKE @selfPattern11 ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern13 ESCAPE '\') AND ("f"."FullName" = @self14 OR substr("f"."FullName", 0 + 1, @length15) = @prefix16)) OR (("f"."FullName" LIKE @selfPattern18 ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern20 ESCAPE '\') AND ("f"."FullName" = @self21 OR substr("f"."FullName", 0 + 1, @length22) = @prefix23) AND (("f"."FullName" NOT LIKE @selfPattern25 ESCAPE '\' AND "f"."FullName" NOT LIKE @nestedPattern27 ESCAPE '\') OR ("f"."FullName" <> @self28 AND substr("f"."FullName", 0 + 1, @length29) <> @prefix30))))
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE "f"."Name" LIKE @pattern ESCAPE '\' AND ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ((("f"."FullName" LIKE @selfPattern11 ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern13 ESCAPE '\') AND ("f"."FullName" = @self14 OR substr("f"."FullName", 0 + 1, @length15) = @prefix16)) OR (("f"."FullName" LIKE @selfPattern18 ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern20 ESCAPE '\') AND ("f"."FullName" = @self21 OR substr("f"."FullName", 0 + 1, @length22) = @prefix23) AND (("f"."FullName" NOT LIKE @selfPattern25 ESCAPE '\' AND "f"."FullName" NOT LIKE @nestedPattern27 ESCAPE '\') OR ("f"."FullName" <> @self28 AND substr("f"."FullName", 0 + 1, @length29) <> @prefix30))))
    ORDER BY "f"."Name", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Name", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Name" > @text OR ("f"."Name" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Name", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Name" > @text OR ("f"."Name" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Name", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Name" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Name" < @text OR ("f"."Name" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Name" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Name desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Name" < @text OR ("f"."Name" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Name" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Name" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."LastWriteTime", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."LastWriteTime" > @time OR ("f"."LastWriteTime" = @time AND "f"."FullName" > @path))
    ORDER BY "f"."LastWriteTime", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."LastWriteTime" > @time OR ("f"."LastWriteTime" = @time AND "f"."FullName" > @path))
    ORDER BY "f"."LastWriteTime", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."LastWriteTime" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."LastWriteTime" < @time OR ("f"."LastWriteTime" = @time AND "f"."FullName" > @path))
    ORDER BY "f"."LastWriteTime" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Modified desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."LastWriteTime" < @time OR ("f"."LastWriteTime" = @time AND "f"."FullName" > @path))
    ORDER BY "f"."LastWriteTime" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."LastWriteTime" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Size", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Size" > @number OR ("f"."Size" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Size", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Size" > @number OR ("f"."Size" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Size", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Size" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Size" < @number OR ("f"."Size" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Size" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Size desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Size" < @number OR ("f"."Size" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Size" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Size" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Extension", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Extension" > @text OR ("f"."Extension" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Extension", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Extension" > @text OR ("f"."Extension" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Extension", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."Extension" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Extension" < @text OR ("f"."Extension" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Extension" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Type desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Extension" < @text OR ("f"."Extension" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Extension" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Extension" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Path desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Path desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Path desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Path desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    ORDER BY "f"."FullName" DESC
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName" DESC, "f2"."Id", "f1"."FileId"
;

## sort=Path desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."FullName" < @path
    ORDER BY "f"."FullName" DESC
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName" DESC, "f2"."Id", "f1"."FileId"
;

## sort=Path desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."FullName" < @path
    ORDER BY "f"."FullName" DESC
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName" DESC, "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Duration" > 0.0
    ORDER BY "f"."Duration", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Duration", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Duration" > 0.0 AND ("f"."Duration" > @seconds OR ("f"."Duration" = @seconds AND "f"."FullName" > @path))
    ORDER BY "f"."Duration", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Duration", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Duration" > 0.0
    ORDER BY "f"."Duration" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Duration" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Duration" > 0.0 AND ("f"."Duration" < @seconds OR ("f"."Duration" = @seconds AND "f"."FullName" > @path))
    ORDER BY "f"."Duration" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Duration" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Duration desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Duration" IS NULL OR "f"."Duration" <= 0.0) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Pixels" > 0
    ORDER BY "f"."Pixels", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Pixels", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Pixels" > 0 AND ("f"."Pixels" > @number OR ("f"."Pixels" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Pixels", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Pixels", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Pixels" IS NULL OR "f"."Pixels" <= 0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Pixels" IS NULL OR "f"."Pixels" <= 0) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Pixels" > 0
    ORDER BY "f"."Pixels" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Pixels" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Pixels" > 0 AND ("f"."Pixels" < @number OR ("f"."Pixels" = @number AND "f"."FullName" > @path))
    ORDER BY "f"."Pixels" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Pixels" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Pixels" IS NULL OR "f"."Pixels" <= 0)
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Resolution desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND ("f"."Pixels" IS NULL OR "f"."Pixels" <= 0) AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NOT NULL
    ORDER BY "f"."Rating", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Rating", "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NOT NULL AND ("f"."Rating" > @stars OR ("f"."Rating" = @stars AND "f"."FullName" > @path))
    ORDER BY "f"."Rating", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Rating", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NOT NULL
    ORDER BY "f"."Rating" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Rating" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NOT NULL AND ("f"."Rating" < @stars OR ("f"."Rating" = @stars AND "f"."FullName" > @path))
    ORDER BY "f"."Rating" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Rating" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Rating desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Rating" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NOT NULL
    ORDER BY "f"."TakenAt", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."TakenAt", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NOT NULL
    ORDER BY "f"."TakenAt" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."TakenAt" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Taken desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."TakenAt" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=False page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NOT NULL
    ORDER BY "f"."Artist", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Artist", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=False page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NOT NULL AND ("f"."Artist" > @text OR ("f"."Artist" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Artist", "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Artist", "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=False page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=True page=1
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT COUNT(*)
FROM (
    SELECT 1
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1)
    LIMIT @p
) AS "f1"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NOT NULL
    ORDER BY "f"."Artist" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Artist" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=True page=2
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NOT NULL AND ("f"."Artist" < @text OR ("f"."Artist" = @text AND "f"."FullName" > @path))
    ORDER BY "f"."Artist" DESC, "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."Artist" DESC, "f2"."FullName", "f2"."Id", "f1"."FileId"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

## sort=Artist desc=True page=3
SELECT "t"."Id", "t"."Name", "t"."Shorthand", "t"."Color", "t"."IsCategory", "t"."IsHidden", "t"."DisambiguationId"
FROM "TagDefinitions" AS "t"
;
SELECT "t"."TagId", "t"."Name"
FROM "TagAliases" AS "t"
;
SELECT "t"."ParentId", "t"."ChildId"
FROM "TagParents" AS "t"
;
SELECT "f2"."FullName", "f2"."Name", "f2"."Extension", "f2"."Size", "f2"."LastWriteTime", "f2"."Width", "f2"."Height", "f2"."Duration", "f2"."Pixels", "f2"."Rating", "f2"."TakenAt", "f2"."MusicTagsVersion", "f2"."TrackTitle", "f2"."Artist", "f2"."AlbumArtist", "f2"."Album", "f2"."TrackNumber", "f2"."DiscNumber", "f2"."ReleaseYear", "f2"."Genre", "f2"."Id", "f1"."TagId", "f1"."FileId"
FROM (
    SELECT "f"."FullName", "f"."Name", "f"."Extension", "f"."Size", "f"."LastWriteTime", "f"."Width", "f"."Height", "f"."Duration", "f"."Pixels", "f"."Rating", "f"."TakenAt", "f"."MusicTagsVersion", "f"."TrackTitle", "f"."Artist", "f"."AlbumArtist", "f"."Album", "f"."TrackNumber", "f"."DiscNumber", "f"."ReleaseYear", "f"."Genre", "f"."Id"
    FROM "Files" AS "f"
    WHERE ("f"."FullName" LIKE @selfPattern ESCAPE '\' OR "f"."FullName" LIKE @nestedPattern ESCAPE '\') AND ("f"."FullName" = @self OR substr("f"."FullName", 0 + 1, @length) = @prefix) AND NOT EXISTS (
        SELECT 1
        FROM "FileTags" AS "f0"
        WHERE "f"."Id" = "f0"."FileId" AND "f0"."TagId" = @hiddenIds1) AND "f"."Artist" IS NULL AND "f"."FullName" > @path
    ORDER BY "f"."FullName"
    LIMIT @p
) AS "f2"
LEFT JOIN "FileTags" AS "f1" ON "f2"."Id" = "f1"."FileId"
ORDER BY "f2"."FullName", "f2"."Id", "f1"."FileId"
;

