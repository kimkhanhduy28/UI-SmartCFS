-- Run against the target MySQL database BEFORE applying migration
-- 20261212000000_InventoryCountUniqueness.
-- This script is read-only. Resolve every returned row manually; it never deletes data.

-- 1) Count codes that will violate the new unique index.
SELECT
    CountCode,
    COUNT(*) AS DuplicateCount,
    GROUP_CONCAT(Id ORDER BY CreatedAt SEPARATOR ',') AS InventoryCountIds
FROM InventoryCounts
GROUP BY CountCode
HAVING COUNT(*) > 1;

-- 2) Count codes that exceed the new varchar(50) limit.
SELECT Id, CountCode, CHAR_LENGTH(CountCode) AS CodeLength
FROM InventoryCounts
WHERE CHAR_LENGTH(CountCode) > 50;

-- 3) Duplicate cargo/location lines inside the same inventory count.
SELECT
    InventoryCountId,
    CargoId,
    LocationId,
    COUNT(*) AS DuplicateLineCount,
    GROUP_CONCAT(Id ORDER BY CreatedAt SEPARATOR ',') AS DetailIds
FROM InventoryCountDetails
GROUP BY InventoryCountId, CargoId, LocationId
HAVING COUNT(*) > 1;

-- Apply the migration only after all three queries return zero rows.
-- Do not automatically delete or merge inventory count history: reconcile
-- duplicate records with warehouse operators and preserve the audit trail.
