USE RabbitMQLab;
GO

IF OBJECT_ID('dbo.Orders', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders
    (
        OrderId INT NOT NULL,
        MessageId NVARCHAR(100) NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        CreatedAt DATETIMEOFFSET NOT NULL,

        CONSTRAINT PK_Orders
            PRIMARY KEY (OrderId),

        CONSTRAINT UQ_Orders_MessageId
            UNIQUE (MessageId)
    );
END;
GO

PRINT 'Table Orders created successfully!';
GO