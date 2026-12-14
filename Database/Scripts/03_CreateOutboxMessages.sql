SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

USE RabbitMQLab;
GO

IF OBJECT_ID('dbo.OutboxMessages', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OutboxMessages
    (
        Id BIGINT IDENTITY(1,1) NOT NULL,

        MessageId NVARCHAR(100) NOT NULL,

        MessageType NVARCHAR(200) NOT NULL,

        Payload NVARCHAR(MAX) NOT NULL,

        CreatedAt DATETIME2 NOT NULL
            CONSTRAINT DF_OutboxMessages_CreatedAt
            DEFAULT SYSUTCDATETIME(),

        PublishedAt DATETIME2 NULL,

        RetryCount INT NOT NULL
            CONSTRAINT DF_OutboxMessages_RetryCount
            DEFAULT 0,

        Error NVARCHAR(2000) NULL,

        CONSTRAINT PK_OutboxMessages
            PRIMARY KEY (Id),

        CONSTRAINT UQ_OutboxMessages_MessageId
            UNIQUE (MessageId)
    );

    CREATE INDEX IX_OutboxMessages_Pending
        ON dbo.OutboxMessages (CreatedAt, Id)
        WHERE PublishedAt IS NULL;
END;
GO

PRINT 'Table OutboxMessages created successfully!';
GO
