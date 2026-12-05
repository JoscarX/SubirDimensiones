USE master;
GO

IF DB_ID(N'AnalisisOpinionesDB') IS NOT NULL
BEGIN
    THROW 50000, N'AnalisisOpinionesDB ya existe. No se realizaron cambios.', 1;
END;

CREATE DATABASE AnalisisOpinionesDB;

EXEC AnalisisOpinionesDB.sys.sp_executesql N'
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    CREATE TABLE dbo.Productos (
        Id int IDENTITY(1, 1) CONSTRAINT PK_Productos PRIMARY KEY,
        Name nvarchar(120) NOT NULL
    );

    CREATE TABLE dbo.Clientes (
        Id int IDENTITY(1, 1) CONSTRAINT PK_Clientes PRIMARY KEY,
        Name nvarchar(120) NOT NULL
    );

    CREATE TABLE dbo.Opiniones (
        Id int IDENTITY(1, 1) CONSTRAINT PK_Opiniones PRIMARY KEY,
        ProductId int NOT NULL,
        CustomerId int NULL,
        Comment nvarchar(2000) NOT NULL,
        Rating int NULL,
        CreatedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_Opiniones_Productos FOREIGN KEY (ProductId) REFERENCES dbo.Productos(Id),
        CONSTRAINT FK_Opiniones_Clientes FOREIGN KEY (CustomerId) REFERENCES dbo.Clientes(Id),
        CONSTRAINT CK_Opiniones_Rating CHECK (Rating BETWEEN 1 AND 5)
    );

    COMMIT TRANSACTION;
';
