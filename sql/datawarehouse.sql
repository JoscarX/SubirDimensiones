USE master;
GO

IF DB_ID(N'AnalisisOpinionesDW') IS NOT NULL
BEGIN
    THROW 50000, N'AnalisisOpinionesDW ya existe. Para agregar la tabla de hechos, ejecute fact_opiniones.sql.', 1;
END;

CREATE DATABASE AnalisisOpinionesDW;

EXEC AnalisisOpinionesDW.sys.sp_executesql N'
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    CREATE TABLE dbo.DIM_PRODUCTOS
    (
        ProductoId INT IDENTITY(1, 1) CONSTRAINT PK_DIM_PRODUCTOS PRIMARY KEY,
        ProductoOrigenId INT NOT NULL CONSTRAINT UQ_DIM_PRODUCTOS_Origen UNIQUE,
        Nombre NVARCHAR(120) NOT NULL
    );

    CREATE TABLE dbo.DIM_FUENTES
    (
        FuenteId INT IDENTITY(1, 1) CONSTRAINT PK_DIM_FUENTES PRIMARY KEY,
        Nombre NVARCHAR(30) NOT NULL CONSTRAINT UQ_DIM_FUENTES_Nombre UNIQUE
    );

    CREATE TABLE dbo.DIM_SENTIMIENTOS
    (
        SentimientoId INT IDENTITY(1, 1) CONSTRAINT PK_DIM_SENTIMIENTOS PRIMARY KEY,
        Nombre NVARCHAR(30) NOT NULL CONSTRAINT UQ_DIM_SENTIMIENTOS_Nombre UNIQUE
    );

    CREATE TABLE dbo.DIM_FECHAS
    (
        FechaId INT CONSTRAINT PK_DIM_FECHAS PRIMARY KEY,
        Fecha DATE NOT NULL CONSTRAINT UQ_DIM_FECHAS_Fecha UNIQUE,
        Dia INT NOT NULL,
        Mes INT NOT NULL,
        Anio INT NOT NULL
    );

    CREATE TABLE dbo.FACT_OPINIONES
    (
        OpinionKey INT IDENTITY(1, 1) CONSTRAINT PK_FACT_OPINIONES PRIMARY KEY,
        OpinionOrigenId NVARCHAR(100) NOT NULL,
        ProductoKey INT NOT NULL,
        FuenteKey INT NOT NULL,
        SentimientoKey INT NOT NULL,
        FechaKey INT NOT NULL,
        Calificacion INT NULL,
        Cantidad INT NOT NULL CONSTRAINT DF_FACT_OPINIONES_Cantidad DEFAULT (1),
        CONSTRAINT UQ_FACT_OPINIONES_Fuente_Opinion UNIQUE (FuenteKey, OpinionOrigenId),
        CONSTRAINT FK_FACT_OPINIONES_Productos FOREIGN KEY (ProductoKey) REFERENCES dbo.DIM_PRODUCTOS (ProductoId),
        CONSTRAINT FK_FACT_OPINIONES_Fuentes FOREIGN KEY (FuenteKey) REFERENCES dbo.DIM_FUENTES (FuenteId),
        CONSTRAINT FK_FACT_OPINIONES_Sentimientos FOREIGN KEY (SentimientoKey) REFERENCES dbo.DIM_SENTIMIENTOS (SentimientoId),
        CONSTRAINT FK_FACT_OPINIONES_Fechas FOREIGN KEY (FechaKey) REFERENCES dbo.DIM_FECHAS (FechaId),
        CONSTRAINT CK_FACT_OPINIONES_Origen CHECK (LEN(LTRIM(RTRIM(OpinionOrigenId))) > 0),
        CONSTRAINT CK_FACT_OPINIONES_Calificacion CHECK (Calificacion BETWEEN 1 AND 5),
        CONSTRAINT CK_FACT_OPINIONES_Cantidad CHECK (Cantidad = 1)
    );

    COMMIT TRANSACTION;
';
