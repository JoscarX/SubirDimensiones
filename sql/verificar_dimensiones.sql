USE AnalisisOpinionesDW;
GO

SELECT ProductoId, ProductoOrigenId, Nombre FROM dbo.DIM_PRODUCTOS ORDER BY ProductoOrigenId;
SELECT FuenteId, Nombre FROM dbo.DIM_FUENTES ORDER BY FuenteId;
SELECT SentimientoId, Nombre FROM dbo.DIM_SENTIMIENTOS ORDER BY SentimientoId;
SELECT FechaId, Fecha, Dia, Mes, Anio FROM dbo.DIM_FECHAS ORDER BY Fecha;

SELECT N'Productos' AS Dimension, COUNT(*) AS Total FROM dbo.DIM_PRODUCTOS
UNION ALL SELECT N'Fuentes', COUNT(*) FROM dbo.DIM_FUENTES
UNION ALL SELECT N'Sentimientos', COUNT(*) FROM dbo.DIM_SENTIMIENTOS
UNION ALL SELECT N'Fechas', COUNT(*) FROM dbo.DIM_FECHAS;

SELECT ProductoOrigenId, COUNT(*) AS Repeticiones
FROM dbo.DIM_PRODUCTOS GROUP BY ProductoOrigenId HAVING COUNT(*) > 1;

SELECT Nombre, COUNT(*) AS Repeticiones
FROM dbo.DIM_FUENTES GROUP BY Nombre HAVING COUNT(*) > 1;

SELECT Nombre, COUNT(*) AS Repeticiones
FROM dbo.DIM_SENTIMIENTOS GROUP BY Nombre HAVING COUNT(*) > 1;

SELECT Fecha, COUNT(*) AS Repeticiones
FROM dbo.DIM_FECHAS GROUP BY Fecha HAVING COUNT(*) > 1;
