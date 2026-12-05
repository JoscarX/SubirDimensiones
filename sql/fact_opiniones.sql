IF DB_ID(N'AnalisisOpinionesDW') IS NULL
BEGIN
    THROW 50001, N'Ejecute datawarehouse.sql para crear el Data Warehouse.', 1;
END;

EXEC AnalisisOpinionesDW.sys.sp_executesql N'
    IF OBJECT_ID(N''dbo.FACT_OPINIONES'', N''U'') IS NULL
    BEGIN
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
    END;
';
