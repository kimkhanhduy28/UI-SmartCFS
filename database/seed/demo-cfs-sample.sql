-- Smart CFS demo dataset (MySQL 8)
-- Safety: this script only writes when DATABASE() contains a standalone "demo" or "dev" segment.
-- Example allowed DB names: smartcfs_demo, ui_smartcfs_dev.
-- It never deletes or overwrites existing business records. Re-running is idempotent by DEMO codes.
-- Run after applying EF Core migrations. Review the selected database before execution.

SET @smartcfs_seed_db := DATABASE();
SET @smartcfs_seed_enabled := IF(
    @smartcfs_seed_db REGEXP '(^|_)(demo|dev)(_|$)',
    1,
    0
);

SELECT
    @smartcfs_seed_db AS selected_database,
    IF(@smartcfs_seed_enabled = 1,
       'DEMO SEED ENABLED: inserting missing DEMO records only',
       'SKIPPED: database name must contain _demo or _dev') AS seed_safety;

START TRANSACTION;

-- 1) Customers and warehouse hierarchy
INSERT INTO Customers
    (Id, CustomerCode, CompanyName, TaxCode, ContactPerson, Email, PhoneNumber, Address, IsActive, CreatedAt)
SELECT UUID(), 'DEMO-CUS-001', 'Công ty TNHH Logistics Minh Phát', '0312345678',
       'Nguyễn Minh Anh', 'ops.minhphat@example.test', '0901000001',
       'Khu chế xuất Tân Thuận, Quận 7, TP. Hồ Chí Minh', 1, UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM Customers WHERE CustomerCode = 'DEMO-CUS-001');

INSERT INTO Customers
    (Id, CustomerCode, CompanyName, TaxCode, ContactPerson, Email, PhoneNumber, Address, IsActive, CreatedAt)
SELECT UUID(), 'DEMO-CUS-002', 'Công ty Cổ phần Xuất nhập khẩu Đại Dương', '0309876543',
       'Trần Hải Nam', 'warehouse.daoduong@example.test', '0901000002',
       'TP. Thủ Đức, TP. Hồ Chí Minh', 1, UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM Customers WHERE CustomerCode = 'DEMO-CUS-002');

INSERT INTO Warehouses
    (Id, WarehouseCode, WarehouseName, Address, Description, TotalArea, IsActive, CreatedAt)
SELECT UUID(), 'DEMO-WH-01', 'Smart CFS – Kho Tân Thuận',
       'Đường B, KCX Tân Thuận, Quận 7, TP. Hồ Chí Minh',
       'Kho demo phục vụ kiểm thử quy trình CFS/LCL.', 5000.000, 1, UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM Warehouses WHERE WarehouseCode = 'DEMO-WH-01');

INSERT INTO WarehouseZones
    (Id, WarehouseId, ZoneCode, ZoneName, Description, IsActive, CreatedAt)
SELECT UUID(), w.Id, 'DEMO-A', 'Khu A – Hàng thường', 'Khu lưu trữ hàng đã kiểm tra đạt.',
       1, UTC_TIMESTAMP(6)
FROM Warehouses w
WHERE @smartcfs_seed_enabled = 1
  AND w.WarehouseCode = 'DEMO-WH-01'
  AND NOT EXISTS (
      SELECT 1 FROM WarehouseZones z
      WHERE z.WarehouseId = w.Id AND z.ZoneCode = 'DEMO-A'
  );

INSERT INTO WarehouseZones
    (Id, WarehouseId, ZoneCode, ZoneName, Description, IsActive, CreatedAt)
SELECT UUID(), w.Id, 'DEMO-Q', 'Khu Q – Chờ xử lý chất lượng', 'Khu cách ly hàng có sai lệch/chờ xác minh.',
       1, UTC_TIMESTAMP(6)
FROM Warehouses w
WHERE @smartcfs_seed_enabled = 1
  AND w.WarehouseCode = 'DEMO-WH-01'
  AND NOT EXISTS (
      SELECT 1 FROM WarehouseZones z
      WHERE z.WarehouseId = w.Id AND z.ZoneCode = 'DEMO-Q'
  );

INSERT INTO WarehouseLocations
    (Id, ZoneId, LocationCode, Description, MaxWeight, MaxVolume, IsActive, CreatedAt)
SELECT UUID(), z.Id, 'DEMO-A-01', 'Kệ A01 – hàng pallet', 5000.000, 40.000, 1, UTC_TIMESTAMP(6)
FROM WarehouseZones z
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND z.ZoneCode = 'DEMO-A'
  AND NOT EXISTS (SELECT 1 FROM WarehouseLocations l WHERE l.ZoneId = z.Id AND l.LocationCode = 'DEMO-A-01');

INSERT INTO WarehouseLocations
    (Id, ZoneId, LocationCode, Description, MaxWeight, MaxVolume, IsActive, CreatedAt)
SELECT UUID(), z.Id, 'DEMO-A-02', 'Kệ A02 – hàng carton', 3000.000, 30.000, 1, UTC_TIMESTAMP(6)
FROM WarehouseZones z
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND z.ZoneCode = 'DEMO-A'
  AND NOT EXISTS (SELECT 1 FROM WarehouseLocations l WHERE l.ZoneId = z.Id AND l.LocationCode = 'DEMO-A-02');

INSERT INTO WarehouseLocations
    (Id, ZoneId, LocationCode, Description, MaxWeight, MaxVolume, IsActive, CreatedAt)
SELECT UUID(), z.Id, 'DEMO-Q-01', 'Vị trí cách ly chờ xử lý', 2000.000, 20.000, 1, UTC_TIMESTAMP(6)
FROM WarehouseZones z
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND z.ZoneCode = 'DEMO-Q'
  AND NOT EXISTS (SELECT 1 FROM WarehouseLocations l WHERE l.ZoneId = z.Id AND l.LocationCode = 'DEMO-Q-01');

-- 2) Inbound: two shipments, containers, B/Ls, receipts and three cargo lines
INSERT INTO Shipments
    (Id, ShipmentCode, CustomerId, Description, CargoType, Status, ExpectedArrival, ActualArrival, CreatedAt)
SELECT UUID(), 'DEMO-SHP-001', c.Id, 'Lô hàng LCL demo – hàng gia dụng', 'LCL',
       'Received', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Customers c
WHERE @smartcfs_seed_enabled = 1 AND c.CustomerCode = 'DEMO-CUS-001'
  AND NOT EXISTS (SELECT 1 FROM Shipments WHERE ShipmentCode = 'DEMO-SHP-001');

INSERT INTO Shipments
    (Id, ShipmentCode, CustomerId, Description, CargoType, Status, ExpectedArrival, ActualArrival, CreatedAt)
SELECT UUID(), 'DEMO-SHP-002', c.Id, 'Lô hàng LCL demo – linh kiện đóng gói', 'LCL',
       'Received', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Customers c
WHERE @smartcfs_seed_enabled = 1 AND c.CustomerCode = 'DEMO-CUS-002'
  AND NOT EXISTS (SELECT 1 FROM Shipments WHERE ShipmentCode = 'DEMO-SHP-002');

INSERT INTO Containers
    (Id, ContainerNumber, ContainerType, MaxWeight, SealNumber, Status, ArrivalDate, CreatedAt)
SELECT UUID(), 'DEMO-CONT-001', '20GP', 28000.000, 'DEMO-SEAL-001',
       'Received', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM Containers WHERE ContainerNumber = 'DEMO-CONT-001');

INSERT INTO Containers
    (Id, ContainerNumber, ContainerType, MaxWeight, SealNumber, Status, ArrivalDate, CreatedAt)
SELECT UUID(), 'DEMO-CONT-002', '40HC', 26000.000, 'DEMO-SEAL-002',
       'Received', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM Containers WHERE ContainerNumber = 'DEMO-CONT-002');

INSERT INTO BillOfLadings
    (Id, BLNumber, ShipmentId, Shipper, Consignee, NotifyParty, PortOfLoading, PortOfDischarge, IssueDate, CreatedAt)
SELECT UUID(), 'DEMO-BL-001', s.Id, 'Demo Exporter Pte Ltd', 'Công ty TNHH Logistics Minh Phát',
       'Minh Phát Logistics', 'SGSIN', 'VNSGN', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-001'
  AND NOT EXISTS (SELECT 1 FROM BillOfLadings WHERE BLNumber = 'DEMO-BL-001');

INSERT INTO BillOfLadings
    (Id, BLNumber, ShipmentId, Shipper, Consignee, NotifyParty, PortOfLoading, PortOfDischarge, IssueDate, CreatedAt)
SELECT UUID(), 'DEMO-BL-002', s.Id, 'Demo Parts Manufacturing Ltd', 'Công ty Cổ phần Xuất nhập khẩu Đại Dương',
       'Đại Dương Import', 'CNSHA', 'VNSGN', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-002'
  AND NOT EXISTS (SELECT 1 FROM BillOfLadings WHERE BLNumber = 'DEMO-BL-002');

INSERT INTO InboundReceipts
    (Id, ReceiptCode, ShipmentId, ContainerId, ReceivedAt, Status, Notes, CreatedAt)
SELECT UUID(), 'DEMO-RCV-001', s.Id, c.Id, UTC_TIMESTAMP(6), 'Partial',
       'Đã putaway một phần; một cargo đang chờ xử lý sai lệch.', UTC_TIMESTAMP(6)
FROM Shipments s CROSS JOIN Containers c
WHERE @smartcfs_seed_enabled = 1
  AND s.ShipmentCode = 'DEMO-SHP-001' AND c.ContainerNumber = 'DEMO-CONT-001'
  AND NOT EXISTS (SELECT 1 FROM InboundReceipts WHERE ReceiptCode = 'DEMO-RCV-001');

INSERT INTO InboundReceipts
    (Id, ReceiptCode, ShipmentId, ContainerId, ReceivedAt, Status, Notes, CreatedAt)
SELECT UUID(), 'DEMO-RCV-002', s.Id, c.Id, UTC_TIMESTAMP(6), 'Stored',
       'Đã kiểm đếm và putaway đủ số lượng thực nhận.', UTC_TIMESTAMP(6)
FROM Shipments s CROSS JOIN Containers c
WHERE @smartcfs_seed_enabled = 1
  AND s.ShipmentCode = 'DEMO-SHP-002' AND c.ContainerNumber = 'DEMO-CONT-002'
  AND NOT EXISTS (SELECT 1 FROM InboundReceipts WHERE ReceiptCode = 'DEMO-RCV-002');

INSERT INTO Cargoes
    (Id, CargoCode, ShipmentId, CargoName, HSCode, Description, Quantity, Unit, GrossWeight, Volume, CreatedAt)
SELECT UUID(), 'DEMO-CGO-001', s.Id, 'Bộ dụng cụ nhà bếp inox', '732393',
       'Hàng nguyên kiện, kiểm đếm đủ.', 120.000, 'CTN', 960.000, 4.800, UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-001'
  AND NOT EXISTS (SELECT 1 FROM Cargoes WHERE CargoCode = 'DEMO-CGO-001');

INSERT INTO Cargoes
    (Id, CargoCode, ShipmentId, CargoName, HSCode, Description, Quantity, Unit, GrossWeight, Volume, CreatedAt)
SELECT UUID(), 'DEMO-CGO-002', s.Id, 'Đèn LED đóng thùng', '940542',
       'Thiếu hụt hai thùng khi kiểm đếm; đang cách ly chờ xác minh.', 60.000, 'CTN', 420.000, 3.200, UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-001'
  AND NOT EXISTS (SELECT 1 FROM Cargoes WHERE CargoCode = 'DEMO-CGO-002');

INSERT INTO Cargoes
    (Id, CargoCode, ShipmentId, CargoName, HSCode, Description, Quantity, Unit, GrossWeight, Volume, CreatedAt)
SELECT UUID(), 'DEMO-CGO-003', s.Id, 'Phụ kiện cơ khí đóng kiện', '732690',
       'Đã kiểm đếm đủ và lưu kho.', 40.000, 'CTN', 600.000, 2.400, UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-002'
  AND NOT EXISTS (SELECT 1 FROM Cargoes WHERE CargoCode = 'DEMO-CGO-003');

-- 3) Inbound inspection: two clean lines and one quantity discrepancy
INSERT INTO CargoInspections
    (Id, InspectionCode, CargoId, InboundReceiptId, InspectionType, ExpectedQuantity, ActualQuantity,
     Condition, HasDamage, DamageDescription, Status, InspectedAt, Notes, CreatedAt)
SELECT UUID(), 'DEMO-INSP-001', g.Id, r.Id, 'Inbound', 120.000, 120.000,
       'Good', 0, NULL, 'Completed', UTC_TIMESTAMP(6), 'Đủ số lượng, không hư hỏng.', UTC_TIMESTAMP(6)
FROM Cargoes g JOIN InboundReceipts r ON r.ReceiptCode = 'DEMO-RCV-001'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-001'
  AND NOT EXISTS (SELECT 1 FROM CargoInspections WHERE InspectionCode = 'DEMO-INSP-001');

INSERT INTO CargoInspections
    (Id, InspectionCode, CargoId, InboundReceiptId, InspectionType, ExpectedQuantity, ActualQuantity,
     Condition, HasDamage, DamageDescription, Status, InspectedAt, Notes, CreatedAt)
SELECT UUID(), 'DEMO-INSP-002', g.Id, r.Id, 'Inbound', 60.000, 58.000,
       'Quantity discrepancy', 0, NULL, 'Completed', UTC_TIMESTAMP(6), 'Thực nhận thiếu 2 thùng so với chứng từ.', UTC_TIMESTAMP(6)
FROM Cargoes g JOIN InboundReceipts r ON r.ReceiptCode = 'DEMO-RCV-001'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-002'
  AND NOT EXISTS (SELECT 1 FROM CargoInspections WHERE InspectionCode = 'DEMO-INSP-002');

INSERT INTO CargoInspections
    (Id, InspectionCode, CargoId, InboundReceiptId, InspectionType, ExpectedQuantity, ActualQuantity,
     Condition, HasDamage, DamageDescription, Status, InspectedAt, Notes, CreatedAt)
SELECT UUID(), 'DEMO-INSP-003', g.Id, r.Id, 'Inbound', 40.000, 40.000,
       'Good', 0, NULL, 'Completed', UTC_TIMESTAMP(6), 'Đủ số lượng, đủ điều kiện nhập kho.', UTC_TIMESTAMP(6)
FROM Cargoes g JOIN InboundReceipts r ON r.ReceiptCode = 'DEMO-RCV-002'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-003'
  AND NOT EXISTS (SELECT 1 FROM CargoInspections WHERE InspectionCode = 'DEMO-INSP-003');

INSERT INTO CargoDiscrepancies
    (Id, DiscrepancyCode, CargoInspectionId, CargoId, DiscrepancyType, ExpectedQuantity, ActualQuantity,
     Description, Severity, Status, CreatedAt)
SELECT UUID(), 'DEMO-DIS-001', i.Id, g.Id, 'Quantity', 60.000, 58.000,
       'Thiếu 2 thùng so với số lượng trên chứng từ giao hàng.', 'High', 'Open', UTC_TIMESTAMP(6)
FROM CargoInspections i JOIN Cargoes g ON g.CargoCode = 'DEMO-CGO-002'
WHERE @smartcfs_seed_enabled = 1 AND i.InspectionCode = 'DEMO-INSP-002'
  AND NOT EXISTS (SELECT 1 FROM CargoDiscrepancies WHERE DiscrepancyCode = 'DEMO-DIS-001');

INSERT INTO CargoHolds
    (Id, HoldCode, CargoId, CargoDiscrepancyId, HoldReason, Status, HeldAt, Notes)
SELECT UUID(), 'DEMO-HOLD-001', g.Id, d.Id,
       'Tạm giữ để xác minh chênh lệch số lượng với chứng từ.', 'Active', UTC_TIMESTAMP(6),
       'Không putaway hoặc xuất hàng cho đến khi sai lệch được xử lý.'
FROM Cargoes g JOIN CargoDiscrepancies d ON d.DiscrepancyCode = 'DEMO-DIS-001'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-002'
  AND NOT EXISTS (SELECT 1 FROM CargoHolds WHERE HoldCode = 'DEMO-HOLD-001');

-- 4) Putaway result: only fully inspected, non-held cargo is posted to stock.
INSERT INTO InventoryBalances
    (Id, CargoId, LocationId, QuantityOnHand, QuantityReserved, Status, LastUpdatedAt, CreatedAt)
SELECT UUID(), g.Id, l.Id, 120.000, 0.000, 'Available', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Cargoes g
JOIN WarehouseLocations l ON l.LocationCode = 'DEMO-A-01'
JOIN WarehouseZones z ON z.Id = l.ZoneId
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-001'
  AND NOT EXISTS (
      SELECT 1 FROM InventoryBalances b WHERE b.CargoId = g.Id AND b.LocationId = l.Id
  );

INSERT INTO InventoryBalances
    (Id, CargoId, LocationId, QuantityOnHand, QuantityReserved, Status, LastUpdatedAt, CreatedAt)
SELECT UUID(), g.Id, l.Id, 40.000, 0.000, 'Available', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Cargoes g
JOIN WarehouseLocations l ON l.LocationCode = 'DEMO-A-02'
JOIN WarehouseZones z ON z.Id = l.ZoneId
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-003'
  AND NOT EXISTS (
      SELECT 1 FROM InventoryBalances b WHERE b.CargoId = g.Id AND b.LocationId = l.Id
  );

INSERT INTO InventoryMovements
    (Id, CargoId, FromLocationId, ToLocationId, MovementType, Quantity, ReferenceCode, Notes, MovementDate, CreatedAt)
SELECT UUID(), g.Id, NULL, l.Id, 'IN', 120.000, 'DEMO-RCV-001',
       'Putaway demo – vị trí DEMO-A-01.', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Cargoes g
JOIN WarehouseLocations l ON l.LocationCode = 'DEMO-A-01'
JOIN WarehouseZones z ON z.Id = l.ZoneId
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-001'
  AND NOT EXISTS (
      SELECT 1 FROM InventoryMovements m
      WHERE m.CargoId = g.Id AND m.ReferenceCode = 'DEMO-RCV-001' AND m.MovementType = 'IN'
  );

INSERT INTO InventoryMovements
    (Id, CargoId, FromLocationId, ToLocationId, MovementType, Quantity, ReferenceCode, Notes, MovementDate, CreatedAt)
SELECT UUID(), g.Id, NULL, l.Id, 'IN', 40.000, 'DEMO-RCV-002',
       'Putaway demo – vị trí DEMO-A-02.', UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)
FROM Cargoes g
JOIN WarehouseLocations l ON l.LocationCode = 'DEMO-A-02'
JOIN WarehouseZones z ON z.Id = l.ZoneId
JOIN Warehouses w ON w.Id = z.WarehouseId AND w.WarehouseCode = 'DEMO-WH-01'
WHERE @smartcfs_seed_enabled = 1 AND g.CargoCode = 'DEMO-CGO-003'
  AND NOT EXISTS (
      SELECT 1 FROM InventoryMovements m
      WHERE m.CargoId = g.Id AND m.ReferenceCode = 'DEMO-RCV-002' AND m.MovementType = 'IN'
  );

-- 5) A pending outbound request for the UI; no stock is reserved until the workflow is approved/picked.
INSERT INTO OutboundOrders
    (Id, OrderCode, CustomerId, ReferenceNumber, RequestedDate, PlannedReleaseDate, Status, Notes, CreatedAt)
SELECT UUID(), 'DEMO-OUT-001', c.Id, 'DEMO-REF-OUT-001',
       UTC_TIMESTAMP(6), DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 2 DAY), 'Pending',
       'Đơn xuất demo đang chờ duyệt; chưa giữ tồn kho.', UTC_TIMESTAMP(6)
FROM Customers c
WHERE @smartcfs_seed_enabled = 1 AND c.CustomerCode = 'DEMO-CUS-001'
  AND NOT EXISTS (SELECT 1 FROM OutboundOrders WHERE OrderCode = 'DEMO-OUT-001');

INSERT INTO OutboundOrderDetails
    (Id, OutboundOrderId, CargoId, RequestedQuantity, ApprovedQuantity, ReleasedQuantity, Unit, Notes, CreatedAt)
SELECT UUID(), o.Id, g.Id, 20.000, 0.000, 0.000, 'CTN',
       'Yêu cầu xuất thử 20 thùng; cần thực hiện duyệt và picking qua UI/API.', UTC_TIMESTAMP(6)
FROM OutboundOrders o JOIN Cargoes g ON g.CargoCode = 'DEMO-CGO-001'
WHERE @smartcfs_seed_enabled = 1 AND o.OrderCode = 'DEMO-OUT-001'
  AND NOT EXISTS (
      SELECT 1 FROM OutboundOrderDetails d
      WHERE d.OutboundOrderId = o.Id AND d.CargoId = g.Id
  );

-- 6) Documents and billing reference data (no fake uploaded file is created)
INSERT INTO CargoDocuments
    (Id, DocumentCode, DocumentName, DocumentType, ShipmentId, CargoId, Status, Notes, CreatedAt)
SELECT UUID(), 'DEMO-DOC-001', 'Bill of Lading – DEMO-BL-001', 'BillOfLading',
       s.Id, NULL, 'Pending', 'Dữ liệu demo metadata; chưa có file upload.', UTC_TIMESTAMP(6)
FROM Shipments s
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-001'
  AND NOT EXISTS (SELECT 1 FROM CargoDocuments WHERE DocumentCode = 'DEMO-DOC-001');

INSERT INTO CargoDocuments
    (Id, DocumentCode, DocumentName, DocumentType, ShipmentId, CargoId, Status, Notes, CreatedAt)
SELECT UUID(), 'DEMO-DOC-002', 'Packing List – DEMO-SHP-002', 'PackingList',
       s.Id, g.Id, 'Pending', 'Dữ liệu demo metadata; chưa có file upload.', UTC_TIMESTAMP(6)
FROM Shipments s JOIN Cargoes g ON g.CargoCode = 'DEMO-CGO-003'
WHERE @smartcfs_seed_enabled = 1 AND s.ShipmentCode = 'DEMO-SHP-002'
  AND NOT EXISTS (SELECT 1 FROM CargoDocuments WHERE DocumentCode = 'DEMO-DOC-002');

INSERT INTO ServiceTypes
    (Id, ServiceCode, ServiceName, Description, DefaultUnitPrice, Unit, IsActive, CreatedAt)
SELECT UUID(), 'DEMO-STO', 'Phí lưu kho', 'Phí lưu kho demo tính theo pallet-ngày.', 25000.00, 'PALLET_DAY', 1, UTC_TIMESTAMP(6)
WHERE @smartcfs_seed_enabled = 1
  AND NOT EXISTS (SELECT 1 FROM ServiceTypes WHERE ServiceCode = 'DEMO-STO');

INSERT INTO ServiceRates
    (Id, ServiceTypeId, RateCode, CustomerType, UnitPrice, Currency, EffectiveFrom, EffectiveTo, IsActive, CreatedAt)
SELECT UUID(), st.Id, 'DEMO-RATE-STO-001', 'STANDARD', 25000.00, 'VND',
       DATE_SUB(UTC_TIMESTAMP(6), INTERVAL 30 DAY), NULL, 1, UTC_TIMESTAMP(6)
FROM ServiceTypes st
WHERE @smartcfs_seed_enabled = 1 AND st.ServiceCode = 'DEMO-STO'
  AND NOT EXISTS (SELECT 1 FROM ServiceRates WHERE RateCode = 'DEMO-RATE-STO-001');

INSERT INTO ServiceCharges
    (Id, ChargeCode, ServiceTypeId, CustomerId, ShipmentId, OutboundOrderId,
     Quantity, UnitPrice, Subtotal, TaxAmount, TotalAmount, Currency, Status, ChargeDate, Description, Notes, CreatedAt)
SELECT UUID(), 'DEMO-CHG-001', st.Id, c.Id, s.Id, NULL,
       4.000, 25000.00, 100000.00, 8000.00, 108000.00, 'VND', 'Pending',
       UTC_TIMESTAMP(6), 'Phí lưu kho demo', 'Phí mẫu; chưa phát hành hóa đơn.', UTC_TIMESTAMP(6)
FROM ServiceTypes st
JOIN Customers c ON c.CustomerCode = 'DEMO-CUS-001'
JOIN Shipments s ON s.ShipmentCode = 'DEMO-SHP-001'
WHERE @smartcfs_seed_enabled = 1 AND st.ServiceCode = 'DEMO-STO'
  AND NOT EXISTS (SELECT 1 FROM ServiceCharges WHERE ChargeCode = 'DEMO-CHG-001');

COMMIT;

-- Quick verification: expected demo record counts. All should remain stable after reruns.
SELECT 'Customers' AS Entity, COUNT(*) AS DemoRows FROM Customers WHERE CustomerCode LIKE 'DEMO-%'
UNION ALL SELECT 'Warehouses', COUNT(*) FROM Warehouses WHERE WarehouseCode LIKE 'DEMO-%'
UNION ALL SELECT 'WarehouseZones', COUNT(*) FROM WarehouseZones WHERE ZoneCode LIKE 'DEMO-%'
UNION ALL SELECT 'WarehouseLocations', COUNT(*) FROM WarehouseLocations WHERE LocationCode LIKE 'DEMO-%'
UNION ALL SELECT 'Shipments', COUNT(*) FROM Shipments WHERE ShipmentCode LIKE 'DEMO-%'
UNION ALL SELECT 'Containers', COUNT(*) FROM Containers WHERE ContainerNumber LIKE 'DEMO-%'
UNION ALL SELECT 'BillOfLadings', COUNT(*) FROM BillOfLadings WHERE BLNumber LIKE 'DEMO-%'
UNION ALL SELECT 'InboundReceipts', COUNT(*) FROM InboundReceipts WHERE ReceiptCode LIKE 'DEMO-%'
UNION ALL SELECT 'Cargoes', COUNT(*) FROM Cargoes WHERE CargoCode LIKE 'DEMO-%'
UNION ALL SELECT 'InventoryBalances', COUNT(*) FROM InventoryBalances b JOIN Cargoes g ON g.Id = b.CargoId WHERE g.CargoCode LIKE 'DEMO-%'
UNION ALL SELECT 'CargoHolds', COUNT(*) FROM CargoHolds WHERE HoldCode LIKE 'DEMO-%'
UNION ALL SELECT 'ServiceCharges', COUNT(*) FROM ServiceCharges WHERE ChargeCode LIKE 'DEMO-%';
