
-- =====================================================
-- Distributed Messaging Lab
-- Lab 8 - Mission 5
-- Database: RabbitMQLab
-- Purpose: Persistent message idempotency
-- =====================================================

-- 1. Create database if it does not exist
IF DB_ID(N'RabbitMQLab') IS NULL
BEGIN
    CREATE DATABASE RabbitMQLab;
    PRINT 'Database RabbitMQLab created.';
END
ELSE
BEGIN
    PRINT 'Database RabbitMQLab already exists.';
END
GO

USE RabbitMQLab;
GO

-- 2. Create ProcessedMessages table if it does not exist
IF OBJECT_ID(N'dbo.ProcessedMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProcessedMessages
    (
        MessageId NVARCHAR(100) NOT NULL,

        ProcessedAt DATETIME2 NOT NULL
            CONSTRAINT DF_ProcessedMessages_ProcessedAt
            DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_ProcessedMessages
            PRIMARY KEY (MessageId)
    );

    PRINT 'Table ProcessedMessages created.';
END
ELSE
BEGIN
    PRINT 'Table ProcessedMessages already exists.';
END
GO

-- 3. Validate database structure
SELECT
    TABLE_SCHEMA,
    TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_NAME = 'ProcessedMessages';
GO
