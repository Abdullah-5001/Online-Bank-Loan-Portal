CREATE SEQUENCE "LoanReferenceNumbers" AS integer START WITH 100001 INCREMENT BY 1 NO CYCLE;


CREATE TABLE "KiborRates" (
    "Id" uuid NOT NULL,
    "Tenor" character varying(20) NOT NULL,
    "Bid" numeric(9,4) NOT NULL,
    "Offer" numeric(9,4) NOT NULL,
    "EffectiveDate" date NOT NULL,
    "Source" character varying(150) NOT NULL,
    "PublishedByUserId" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_KiborRates" PRIMARY KEY ("Id")
);


CREATE TABLE "LoanProducts" (
    "Id" uuid NOT NULL,
    "Name" character varying(100) NOT NULL,
    "Description" character varying(500) NOT NULL,
    "Category" character varying(30) NOT NULL,
    "KiborTenor" character varying(20) NOT NULL,
    "Spread" numeric(9,4) NOT NULL,
    "MinAmount" numeric(18,2) NOT NULL,
    "MaxAmount" numeric(18,2) NOT NULL,
    "MinTenureMonths" integer NOT NULL,
    "MaxTenureMonths" integer NOT NULL,
    "ProcessingFeePercent" numeric(9,4) NOT NULL,
    "IsActive" boolean NOT NULL,
    "UpdatedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_LoanProducts" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_LoanProducts_Amounts" CHECK ("MinAmount" > 0 AND "MaxAmount" >= "MinAmount"),
    CONSTRAINT "CK_LoanProducts_Tenure" CHECK ("MinTenureMonths" >= 1 AND "MaxTenureMonths" >= "MinTenureMonths" AND "MaxTenureMonths" <= 360)
);


CREATE TABLE "Users" (
    "Id" uuid NOT NULL,
    "FullName" character varying(100) NOT NULL,
    "NationalIdNumber" character varying(15) NOT NULL,
    "Email" character varying(254) NOT NULL,
    "PhoneNumber" character varying(20) NOT NULL,
    "PasswordHash" character varying(100) NOT NULL,
    "Role" character varying(20) NOT NULL,
    "IsActive" boolean NOT NULL,
    "HomeAddress" character varying(250),
    "City" character varying(60),
    "ResidencyStatus" character varying(50),
    "EmployerName" character varying(150),
    "BusinessName" character varying(150),
    "BusinessType" character varying(100),
    "BusinessRegistrationNo" character varying(50),
    "FailedLoginCount" integer NOT NULL,
    "LockoutEndsAt" timestamp with time zone,
    "LastLoginAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
);


CREATE TABLE "LoanApplications" (
    "Id" uuid NOT NULL,
    "ReferenceNumber" character varying(20) NOT NULL,
    "CustomerId" uuid NOT NULL,
    "LoanProductId" uuid NOT NULL,
    "Purpose" character varying(300),
    "RequestedAmount" numeric(18,2) NOT NULL,
    "TenureMonths" integer NOT NULL,
    "MonthlySalary" numeric(18,2) NOT NULL,
    "MonthlyBusinessProfit" numeric(18,2) NOT NULL,
    "ExistingMonthlyObligations" numeric(18,2) NOT NULL,
    "KiborTenor" character varying(20) NOT NULL,
    "KiborRate" numeric(9,4) NOT NULL,
    "KiborEffectiveDate" date NOT NULL,
    "Spread" numeric(9,4) NOT NULL,
    "AnnualInterestRate" numeric(9,4) NOT NULL,
    "ProcessingFee" numeric(18,2) NOT NULL,
    "MonthlyInstallment" numeric(18,2) NOT NULL,
    "TotalInterest" numeric(18,2) NOT NULL,
    "TotalPayable" numeric(18,2) NOT NULL,
    "QualifyingMonthlyIncome" numeric(18,2) NOT NULL,
    "MaxEligibleAmount" numeric(18,2) NOT NULL,
    "DebtBurdenRatio" numeric(9,2) NOT NULL,
    "Status" character varying(20) NOT NULL,
    "SubmittedAt" timestamp with time zone NOT NULL,
    "UpdatedAt" timestamp with time zone,
    "DecidedAt" timestamp with time zone,
    "ClosedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_LoanApplications" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_LoanApplications_Amount" CHECK ("RequestedAmount" > 0),
    CONSTRAINT "CK_LoanApplications_Tenure" CHECK ("TenureMonths" BETWEEN 1 AND 360),
    CONSTRAINT "FK_LoanApplications_LoanProducts_LoanProductId" FOREIGN KEY ("LoanProductId") REFERENCES "LoanProducts" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_LoanApplications_Users_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "RefreshTokens" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "TokenHash" character varying(64) NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "RevokedAt" timestamp with time zone,
    "ReplacedByTokenHash" character varying(64),
    "CreatedByIp" character varying(45),
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_RefreshTokens" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_RefreshTokens_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);


CREATE TABLE "ApplicationEvents" (
    "Id" uuid NOT NULL,
    "LoanApplicationId" uuid NOT NULL,
    "Type" character varying(40) NOT NULL,
    "Description" character varying(600) NOT NULL,
    "ActorUserId" uuid,
    "ActorName" character varying(100) NOT NULL,
    "OccurredAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_ApplicationEvents" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ApplicationEvents_LoanApplications_LoanApplicationId" FOREIGN KEY ("LoanApplicationId") REFERENCES "LoanApplications" ("Id") ON DELETE CASCADE
);


CREATE TABLE "Documents" (
    "Id" uuid NOT NULL,
    "LoanApplicationId" uuid,
    "UploadedByUserId" uuid NOT NULL,
    "DocumentType" character varying(30) NOT NULL,
    "OriginalFileName" character varying(200) NOT NULL,
    "ContentType" character varying(100) NOT NULL,
    "SizeBytes" bigint NOT NULL,
    "StorageKey" character varying(100) NOT NULL,
    "EncryptionMetadata" character varying(100) NOT NULL,
    "Sha256" character(64) NOT NULL,
    "UploadedAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Documents" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Documents_LoanApplications_LoanApplicationId" FOREIGN KEY ("LoanApplicationId") REFERENCES "LoanApplications" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "OfficerAssignments" (
    "Id" uuid NOT NULL,
    "LoanApplicationId" uuid NOT NULL,
    "LoanOfficerId" uuid NOT NULL,
    "Slot" integer NOT NULL,
    "Decision" character varying(20) NOT NULL,
    "Comments" character varying(1000),
    "AssignedByUserId" uuid NOT NULL,
    "AssignedAt" timestamp with time zone NOT NULL,
    "DecidedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OfficerAssignments" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_OfficerAssignments_Slot" CHECK ("Slot" IN (1, 2)),
    CONSTRAINT "FK_OfficerAssignments_LoanApplications_LoanApplicationId" FOREIGN KEY ("LoanApplicationId") REFERENCES "LoanApplications" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_OfficerAssignments_Users_LoanOfficerId" FOREIGN KEY ("LoanOfficerId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "PaymentLogs" (
    "Id" uuid NOT NULL,
    "LoanApplicationId" uuid NOT NULL,
    "AmountPaid" numeric(18,2) NOT NULL,
    "PaymentDate" date NOT NULL,
    "TransactionReference" character varying(50) NOT NULL,
    "ReceiptDocumentId" uuid NOT NULL,
    "RecordedByUserId" uuid NOT NULL,
    "RecordedAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PaymentLogs" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_PaymentLogs_Amount" CHECK ("AmountPaid" > 0),
    CONSTRAINT "FK_PaymentLogs_Documents_ReceiptDocumentId" FOREIGN KEY ("ReceiptDocumentId") REFERENCES "Documents" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_PaymentLogs_LoanApplications_LoanApplicationId" FOREIGN KEY ("LoanApplicationId") REFERENCES "LoanApplications" ("Id") ON DELETE RESTRICT
);


CREATE INDEX "IX_ApplicationEvents_LoanApplicationId_OccurredAt" ON "ApplicationEvents" ("LoanApplicationId", "OccurredAt");


CREATE INDEX "IX_ApplicationEvents_OccurredAt" ON "ApplicationEvents" ("OccurredAt");


CREATE INDEX "IX_Documents_LoanApplicationId_DocumentType" ON "Documents" ("LoanApplicationId", "DocumentType");


CREATE INDEX "IX_Documents_UploadedByUserId_LoanApplicationId" ON "Documents" ("UploadedByUserId", "LoanApplicationId");


CREATE UNIQUE INDEX "IX_KiborRates_EffectiveDate_Tenor" ON "KiborRates" ("EffectiveDate", "Tenor");


CREATE INDEX "IX_KiborRates_Tenor_EffectiveDate" ON "KiborRates" ("Tenor", "EffectiveDate");


CREATE INDEX "IX_LoanApplications_CustomerId_Status" ON "LoanApplications" ("CustomerId", "Status");


CREATE INDEX "IX_LoanApplications_LoanProductId" ON "LoanApplications" ("LoanProductId");


CREATE UNIQUE INDEX "IX_LoanApplications_ReferenceNumber" ON "LoanApplications" ("ReferenceNumber");


CREATE INDEX "IX_LoanApplications_Status_SubmittedAt" ON "LoanApplications" ("Status", "SubmittedAt");


CREATE INDEX "IX_LoanProducts_IsActive_Category" ON "LoanProducts" ("IsActive", "Category");


CREATE UNIQUE INDEX "IX_OfficerAssignments_LoanApplicationId_LoanOfficerId" ON "OfficerAssignments" ("LoanApplicationId", "LoanOfficerId");


CREATE UNIQUE INDEX "IX_OfficerAssignments_LoanApplicationId_Slot" ON "OfficerAssignments" ("LoanApplicationId", "Slot");


CREATE INDEX "IX_OfficerAssignments_LoanOfficerId_Decision" ON "OfficerAssignments" ("LoanOfficerId", "Decision");


CREATE INDEX "IX_PaymentLogs_LoanApplicationId_PaymentDate" ON "PaymentLogs" ("LoanApplicationId", "PaymentDate");


CREATE UNIQUE INDEX "IX_PaymentLogs_LoanApplicationId_TransactionReference" ON "PaymentLogs" ("LoanApplicationId", "TransactionReference");


CREATE UNIQUE INDEX "IX_PaymentLogs_ReceiptDocumentId" ON "PaymentLogs" ("ReceiptDocumentId");


CREATE UNIQUE INDEX "IX_RefreshTokens_TokenHash" ON "RefreshTokens" ("TokenHash");


CREATE INDEX "IX_RefreshTokens_UserId_RevokedAt" ON "RefreshTokens" ("UserId", "RevokedAt");


CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");


CREATE UNIQUE INDEX "IX_Users_NationalIdNumber" ON "Users" ("NationalIdNumber");


CREATE INDEX "IX_Users_Role_IsActive" ON "Users" ("Role", "IsActive");


