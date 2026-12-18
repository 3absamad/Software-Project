IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [accounts] (
    [Id] uniqueidentifier NOT NULL,
    [Phone] nvarchar(32) NOT NULL,
    [PasswordHash] nvarchar(512) NOT NULL,
    [Role] nvarchar(16) NOT NULL,
    [IsBlocked] bit NOT NULL,
    [BlockedUntil] datetimeoffset NULL,
    [VelocityResetAt] datetimeoffset NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_accounts] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [fraud_limits] (
    [Id] int NOT NULL IDENTITY,
    [Minimum] decimal(18,2) NOT NULL,
    [Maximum] decimal(18,2) NOT NULL,
    [BasicDaily] decimal(18,2) NOT NULL,
    [VerifiedDaily] decimal(18,2) NOT NULL,
    [MaxAttempts] int NOT NULL,
    [WindowSeconds] int NOT NULL,
    [BlockMinutes] int NOT NULL,
    CONSTRAINT [PK_fraud_limits] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [ledger_transactions] (
    [Id] uniqueidentifier NOT NULL,
    [PaymentId] uniqueidentifier NULL,
    [Operation] nvarchar(32) NOT NULL,
    [At] datetimeoffset NOT NULL,
    CONSTRAINT [PK_ledger_transactions] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [wallets] (
    [Id] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_wallets] PRIMARY KEY ([Id])
);
GO

CREATE TABLE [agent_profiles] (
    [AccountId] uniqueidentifier NOT NULL,
    [IsAuthorized] bit NOT NULL,
    CONSTRAINT [PK_agent_profiles] PRIMARY KEY ([AccountId]),
    CONSTRAINT [FK_agent_profiles_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [accounts] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [customer_profiles] (
    [AccountId] uniqueidentifier NOT NULL,
    [IsVerified] bit NOT NULL,
    CONSTRAINT [PK_customer_profiles] PRIMARY KEY ([AccountId]),
    CONSTRAINT [FK_customer_profiles_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [accounts] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [fraud_attempts] (
    [PaymentId] uniqueidentifier NOT NULL,
    [AccountId] uniqueidentifier NOT NULL,
    [At] datetimeoffset NOT NULL,
    [RejectionReason] nvarchar(64) NULL,
    CONSTRAINT [PK_fraud_attempts] PRIMARY KEY ([PaymentId]),
    CONSTRAINT [FK_fraud_attempts_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [accounts] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [audit_logs] (
    [Id] uniqueidentifier NOT NULL,
    [Actor] nvarchar(128) NOT NULL,
    [Action] nvarchar(64) NOT NULL,
    [Reference] nvarchar(256) NOT NULL,
    [Reason] nvarchar(max) NOT NULL,
    [At] datetimeoffset NOT NULL,
    [LedgerId] uniqueidentifier NULL,
    CONSTRAINT [PK_audit_logs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_audit_logs_ledger_transactions_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [ledger_transactions] ([Id]) ON DELETE NO ACTION
);
GO

CREATE TABLE [wallet_top_ups] (
    [Id] uniqueidentifier NOT NULL,
    [ActorId] uniqueidentifier NOT NULL,
    [AccountId] uniqueidentifier NOT NULL,
    [LedgerId] uniqueidentifier NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Source] nvarchar(16) NOT NULL,
    [At] datetimeoffset NOT NULL,
    CONSTRAINT [PK_wallet_top_ups] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_wallet_top_ups_ledger_transactions_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [ledger_transactions] ([Id]) ON DELETE CASCADE
);
GO

CREATE TABLE [ledger_entries] (
    [Id] uniqueidentifier NOT NULL,
    [TransactionId] uniqueidentifier NOT NULL,
    [AccountId] uniqueidentifier NULL,
    [Bucket] nvarchar(32) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_ledger_entries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ledger_entries_ledger_transactions_TransactionId] FOREIGN KEY ([TransactionId]) REFERENCES [ledger_transactions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ledger_entries_wallets_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [wallets] ([Id])
);
GO

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'BasicDaily', N'BlockMinutes', N'MaxAttempts', N'Maximum', N'Minimum', N'VerifiedDaily', N'WindowSeconds') AND [object_id] = OBJECT_ID(N'[fraud_limits]'))
    SET IDENTITY_INSERT [fraud_limits] ON;
INSERT INTO [fraud_limits] ([Id], [BasicDaily], [BlockMinutes], [MaxAttempts], [Maximum], [Minimum], [VerifiedDaily], [WindowSeconds])
VALUES (1, 5000.0, 10, 5, 10000.0, 5.0, 30000.0, 60);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'BasicDaily', N'BlockMinutes', N'MaxAttempts', N'Maximum', N'Minimum', N'VerifiedDaily', N'WindowSeconds') AND [object_id] = OBJECT_ID(N'[fraud_limits]'))
    SET IDENTITY_INSERT [fraud_limits] OFF;
GO

CREATE UNIQUE INDEX [IX_accounts_Phone] ON [accounts] ([Phone]);
GO

CREATE UNIQUE INDEX [IX_audit_logs_LedgerId_Action] ON [audit_logs] ([LedgerId], [Action]) WHERE [LedgerId] IS NOT NULL;
GO

CREATE INDEX [IX_fraud_attempts_AccountId_At] ON [fraud_attempts] ([AccountId], [At]);
GO

CREATE INDEX [IX_ledger_entries_AccountId_Bucket] ON [ledger_entries] ([AccountId], [Bucket]);
GO

CREATE INDEX [IX_ledger_entries_TransactionId] ON [ledger_entries] ([TransactionId]);
GO

CREATE UNIQUE INDEX [IX_ledger_transactions_PaymentId_Operation] ON [ledger_transactions] ([PaymentId], [Operation]) WHERE [PaymentId] IS NOT NULL;
GO

CREATE UNIQUE INDEX [IX_wallet_top_ups_LedgerId] ON [wallet_top_ups] ([LedgerId]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215124655_InitialCreate', N'8.0.11');
GO

COMMIT;
GO

