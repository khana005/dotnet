# Database Design — Consumer Complaint and Product Feedback Portal

## 1. Engine & Strategy
- **Database:** Microsoft SQL Server database `ConsumerComplaintDB` (LocalDB `(localdb)\MSSQLLocalDB` for local development; configurable via `ConnectionStrings:DefaultConnection`).
- **ORM:** Entity Framework Core (Code First) with Fluent API configurations (`IEntityTypeConfiguration<T>`).
- **Timestamps:** All timestamps stored in UTC (`DateTime` / `DateTimeOffset` UTC). Entities inherit `BaseEntity` (`CreatedAtUtc`, `UpdatedAtUtc`, `IsDeleted`, `DeletedAtUtc`) with automatic audit timestamping in `SaveChangesAsync`.
- **Transactions:** Explicit `IDbContextTransaction` around multi-entity atomic workflows (complaint creation + initial status history + audit log + notification; escalation batch updates; resolution + corrective action).

## 2. Core Entities & Relationships

| Entity | Key Columns & Purpose | Relationships |
|---|---|---|
| `ApplicationUser` | Extends `IdentityUser`; `FullName`, `IsSuspended`, `PreferredLanguage`, `CreatedAtUtc` | 1:0..1 `ConsumerProfile`, 1:0..1 `CompanyRepresentative`, 1:N `Notification`, 1:N `AuditLog` |
| `ConsumerProfile` | `Id`, `UserId` (FK), `PhoneNumber`, `City`, `State`, `PostalCode`, `AddressLine` | 1:1 `ApplicationUser`, 1:N `Complaint`, 1:N `ComplaintFeedback` |
| `Company` | `Id`, `Name`, `RegistrationNumber` (Unique), `SupportEmail`, `Website`, `Industry`, `IsVerified`, `IsActive` | 1:N `CompanyRepresentative`, 1:N `Product`, 1:N `Complaint` |
| `CompanyRepresentative` | `Id`, `UserId` (FK), `CompanyId` (FK), `JobTitle`, `Department`, `IsLeadRepresentative` | N:1 `Company`, 1:1 `ApplicationUser`, 1:N assigned `Complaint` |
| `Product` | `Id`, `CompanyId` (FK), `CategoryId` (FK), `Name`, `SkuOrModel`, `IsMedicalDevice`, `ManufacturerName` | N:1 `Company`, N:1 `ComplaintCategory`, 1:N `Complaint` |
| `ComplaintCategory` | `Id`, `Name`, `ParentCategoryId` (self-FK for subcategories), `DefaultPriority`, `IsMedTechCategory`, `IsActive` | Self-referencing hierarchy, 1:N `Complaint`, 1:N `Product` |
| `SLAPolicy` | `Id`, `Name`, `Priority` (Unique), `ResolutionHours` (24/48/72/120), `WarningThresholdPercent`, `EscalationIntervalHours`, `IsActive` | Referenced by SLA evaluation service |
| `Complaint` | `Id`, `ReferenceNumber` (Unique e.g. `CMP-2026-000101`), `ConsumerId` (FK), `CompanyId` (FK), `ProductId` (FK), `CategoryId` (FK), `SubcategoryId` (FK?), `AssignedRepresentativeId` (FK?), `AssignedAdminId` (FK?), `Title`, `Description`, `Priority`, `Status`, `PurchaseDate`, `PurchaseAmount`, `InvoiceNumber`, `SlaDeadlineUtc`, `SlaWarningSent`, `EscalationLevel`, `ResolutionSummary`, `ResolvedAtUtc`, `ClosedAtUtc`, `ReopenCount`, MedTech fields (`DeviceModel`, `BatchLotNumber`, `ManufacturerName`, `IncidentSeverity`), `DuplicateOfComplaintId` | Central aggregate linking Consumer, Company, Product, Category, Attachments, Messages, StatusHistory, Escalations, CorrectiveActions, Feedback |
| `ComplaintAttachment` | `Id`, `ComplaintId` (FK), `UploadedByUserId` (FK), `OriginalFileName`, `StoredFileName`, `ContentType`, `FileSizeBytes`, `AttachmentType` (Evidence / InvestigationReport), `IsInternalOnly` | N:1 `Complaint` |
| `ComplaintMessage` | `Id`, `ComplaintId` (FK), `SenderUserId` (FK), `SenderRole`, `MessageText`, `IsInternalNote` | N:1 `Complaint` |
| `ComplaintStatusHistory` | `Id`, `ComplaintId` (FK), `FromStatus`, `ToStatus`, `ChangedByUserId` (FK), `ActorName`, `ActorRole`, `Comments`, `ChangedAtUtc` | N:1 `Complaint` |
| `EscalationHistory` | `Id`, `ComplaintId` (FK), `FromLevel`, `ToLevel`, `Reason`, `IsAutomatic`, `TriggeredByUserId` (FK?), `NotifiedRoles`, `EscalatedAtUtc` | N:1 `Complaint` |
| `CorrectiveAction` | `Id`, `ComplaintId` (FK), `RecordedByRepId` (FK), `RootCauseAnalysis`, `ActionPlan`, `PreventiveMeasures`, `TargetCompletionUtc`, `IsCompleted` | N:1 `Complaint` |
| `ComplaintFeedback` | `Id`, `ComplaintId` (FK, Unique), `ConsumerId` (FK), `Rating` (1-5), `ResponseSpeedRating` (1-5), `Comments`, `WouldRecommend` | 1:1 `Complaint` |
| `ProductReview` | `Id`, `ProductId` (FK), `ConsumerId` (FK), `ComplaintId` (FK, Unique), `Rating` (1-5), `Title`, `ReviewText`, `WouldRecommend` | One review per consumer/product; tied to that consumer's complaint after a resolution is proposed |
| `Notification` | `Id`, `UserId` (FK), `ComplaintId` (FK?), `Title`, `Message`, `Type`, `Channel` (InApp/EmailReady/SmsReady), `IsRead`, `ReadAtUtc` | N:1 `ApplicationUser` |
| `AuditLog` | `Id`, `UserId` (FK?), `UserEmail`, `UserRole`, `Action`, `EntityType`, `EntityId`, `Details`, `IpAddress`, `CorrelationId`, `TimestampUtc` | Standalone immutable log |
| `PlatformSetting` | `Id`, `SettingKey` (Unique), `SettingValue`, `Description`, `UpdatedByUserId` | Admin-configurable settings |

## 3. Indexing Strategy
- `Complaint.ReferenceNumber`: Unique Index (instant lookup & QR tracking).
- `Complaint (Status, SlaDeadlineUtc)`: Composite Index (fast background SLA polling without full table scans).
- `Complaint (CompanyId, Status, CreatedAtUtc)`: Composite Index (company portal filtering).
- `Complaint (ConsumerId, CreatedAtUtc)`: Composite Index (consumer history).
- `ComplaintCategory.Name` & `Company.RegistrationNumber`: Unique Indexes.
- `ProductReview (ProductId, ConsumerId)`: Unique Index prevents duplicate consumer reviews for a product.
- `Notification (UserId, IsRead, CreatedAtUtc)`: Composite Index (unread badge count & inbox).
- `AuditLog (TimestampUtc, EntityType)`: Composite Index (admin audit filtering).
- `SQL Server DeleteBehavior`: Explicit `Restrict` / `NoAction` on cross-branch FKs (e.g., `Consumer` -> `Complaint`, `Company` -> `Complaint`, `AssignedRepresentative` -> `Complaint`) to avoid SQL Server multiple cascade path errors.
