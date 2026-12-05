USE AnalisisOpinionesDW;
GO

SELECT OpinionKey, OpinionOrigenId, ProductoKey, FuenteKey, SentimientoKey, FechaKey, Calificacion, Cantidad
FROM dbo.FACT_OPINIONES
ORDER BY OpinionKey;

SELECT COUNT(*) AS TotalOpiniones
FROM dbo.FACT_OPINIONES;

SELECT FuenteKey, OpinionOrigenId, COUNT(*) AS Repeticiones
FROM dbo.FACT_OPINIONES
GROUP BY FuenteKey, OpinionOrigenId
HAVING COUNT(*) > 1;

SELECT p.ProductoId, p.Nombre, SUM(f.Cantidad) AS Opiniones
FROM dbo.FACT_OPINIONES AS f
INNER JOIN dbo.DIM_PRODUCTOS AS p ON p.ProductoId = f.ProductoKey
GROUP BY p.ProductoId, p.Nombre
ORDER BY p.ProductoId;

SELECT o.Nombre AS Fuente, SUM(f.Cantidad) AS Opiniones
FROM dbo.FACT_OPINIONES AS f
INNER JOIN dbo.DIM_FUENTES AS o ON o.FuenteId = f.FuenteKey
GROUP BY o.Nombre
ORDER BY o.Nombre;

SELECT s.Nombre AS Sentimiento, SUM(f.Cantidad) AS Opiniones
FROM dbo.FACT_OPINIONES AS f
INNER JOIN dbo.DIM_SENTIMIENTOS AS s ON s.SentimientoId = f.SentimientoKey
GROUP BY s.Nombre
ORDER BY s.Nombre;

SELECT d.Anio, d.Mes, SUM(f.Cantidad) AS Opiniones
FROM dbo.FACT_OPINIONES AS f
INNER JOIN dbo.DIM_FECHAS AS d ON d.FechaId = f.FechaKey
GROUP BY d.Anio, d.Mes
ORDER BY d.Anio, d.Mes;

SELECT p.ProductoId, p.Nombre, COUNT(f.Calificacion) AS CalificacionesDisponibles,
    AVG(CAST(f.Calificacion AS DECIMAL(10, 2))) AS CalificacionPromedio
FROM dbo.FACT_OPINIONES AS f
INNER JOIN dbo.DIM_PRODUCTOS AS p ON p.ProductoId = f.ProductoKey
GROUP BY p.ProductoId, p.Nombre
ORDER BY p.ProductoId;
