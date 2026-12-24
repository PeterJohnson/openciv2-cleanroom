-- Open the earlier openciv2-analysis/1 database as main, then run
-- ATTACH DATABASE 'after.sqlite' AS later;
-- This compares stored bytes. A slot can be empty or reused.
WITH slots AS (
    SELECT section, slot FROM main.records
    UNION
    SELECT section, slot FROM later.records
)
SELECT s.section, s.slot,
       CASE WHEN a.slot IS NULL THEN 'added'
            WHEN b.slot IS NULL THEN 'removed'
            ELSE 'changed' END AS change,
       a.source_offset AS earlier_offset, b.source_offset AS later_offset
FROM slots AS s
LEFT JOIN main.records AS a USING (section, slot)
LEFT JOIN later.records AS b USING (section, slot)
WHERE a.raw IS NOT b.raw
ORDER BY s.section, s.slot;
