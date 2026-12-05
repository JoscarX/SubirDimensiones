SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @Productos TABLE (Id int PRIMARY KEY, Name nvarchar(120));
INSERT @Productos VALUES
    (1, N'Teclado compacto'), (2, N'Ratón óptico'),
    (3, N'Soporte para portátil'), (4, N'Lámpara de escritorio');

DECLARE @Clientes TABLE (Id int PRIMARY KEY, Name nvarchar(120));
INSERT @Clientes VALUES
    (1, N'Cliente de demostración A'), (2, N'Cliente de demostración B'),
    (3, N'Cliente de demostración C');

IF NOT EXISTS (SELECT 1 FROM [AnalisisOpinionesDB].dbo.Productos)
BEGIN
    SET IDENTITY_INSERT [AnalisisOpinionesDB].dbo.Productos ON;
    INSERT [AnalisisOpinionesDB].dbo.Productos (Id, Name) SELECT Id, Name FROM @Productos;
    SET IDENTITY_INSERT [AnalisisOpinionesDB].dbo.Productos OFF;
END;

IF NOT EXISTS (SELECT 1 FROM [AnalisisOpinionesDB].dbo.Clientes)
BEGIN
    SET IDENTITY_INSERT [AnalisisOpinionesDB].dbo.Clientes ON;
    INSERT [AnalisisOpinionesDB].dbo.Clientes (Id, Name) SELECT Id, Name FROM @Clientes;
    SET IDENTITY_INSERT [AnalisisOpinionesDB].dbo.Clientes OFF;
END;

IF EXISTS (SELECT Id, Name FROM @Productos EXCEPT SELECT Id, Name FROM [AnalisisOpinionesDB].dbo.Productos)
    OR EXISTS (SELECT Id, Name FROM @Clientes EXCEPT SELECT Id, Name FROM [AnalisisOpinionesDB].dbo.Clientes)
BEGIN
    THROW 50001, N'Los productos o clientes de referencia no coinciden con los datos de demostración.', 1;
END;

DECLARE @Resenas TABLE (
    ProductId int,
    CustomerId int,
    Comment nvarchar(2000),
    Rating int,
    CreatedAt datetimeoffset
);

INSERT @Resenas (ProductId, CustomerId, Comment, Rating, CreatedAt)
VALUES
    (1, 1, N'Buen tacto al escribir.', 5, '2026-10-02T12:00:00-03:00'),
    (2, 2, N'Funciona bien en superficies lisas.', 4, '2026-10-05T12:00:00-03:00'),
    (3, 3, N'Eleva la pantalla a una altura cómoda.', 5, '2026-10-08T12:00:00-03:00'),
    (4, 1, N'Me gustaría un nivel más bajo de brillo.', 3, '2026-10-11T12:00:00-03:00'),
    (1, 2, N'Lo compré en oferta y las teclas conservan el acabado tras seis meses.', 5, '2026-10-12T15:00:00-03:00'),
    (1, 3, N'La tecla de mayúsculas dejó de responder a la semana de recibirlo.', 1, '2026-10-13T11:00:00-03:00'),
    (1, 1, N'Recogí el pedido en tienda y pude conectarlo al equipo sin instalar nada.', 4, '2026-10-14T09:00:00-03:00'),
    (1, 2, N'Cumple para escribir correos, aunque la carcasa se flexiona un poco.', 3, '2026-10-15T14:00:00-03:00'),
    (2, 3, N'Compré un segundo ratón porque el primero duró dos años de trabajo diario.', 5, '2026-10-16T10:00:00-03:00'),
    (2, 1, N'El cable empezó a fallar cerca del conector antes de que venciera la garantía.', 2, '2026-10-17T11:00:00-03:00'),
    (2, 2, N'El pedido llegó al día siguiente y el tamaño es el indicado en la ficha.', 4, '2026-10-18T13:00:00-03:00'),
    (2, 3, N'Lo uso en el portátil de viaje y cumple para el precio que pagué.', 3, '2026-10-19T17:00:00-03:00'),
    (3, 1, N'La caja traía todos los tornillos y pude montarlo con la llave incluida.', 4, '2026-10-20T14:00:00-03:00'),
    (3, 2, N'El borde frontal presiona mis muñecas cuando escribo sin teclado externo.', 2, '2026-10-21T15:00:00-03:00'),
    (3, 3, N'El soporte sigue nivelado después de tres meses con un portátil de 15 pulgadas.', 5, '2026-10-22T10:00:00-03:00'),
    (3, 1, N'El material es aceptable, pero encontré uno similar por menos después de comprarlo.', 3, '2026-10-23T16:00:00-03:00'),
    (4, 2, N'La base deja espacio para mis cuadernos y se mantiene estable.', 5, '2026-10-24T09:00:00-03:00'),
    (4, 3, N'El regulador empezó a parpadear a las dos semanas y tuve que devolverla.', 1, '2026-10-25T11:00:00-03:00'),
    (4, 1, N'La compré para leer por la noche y el envío llegó en la fecha indicada.', 4, '2026-10-26T13:00:00-03:00'),
    (4, 2, N'La iluminación es adecuada para leer, aunque el cable apenas llega al enchufe.', 3, '2026-10-27T18:00:00-03:00');

INSERT [AnalisisOpinionesDB].dbo.Opiniones (ProductId, CustomerId, Comment, Rating, CreatedAt)
SELECT seed.ProductId, seed.CustomerId, seed.Comment, seed.Rating, seed.CreatedAt
FROM @Resenas AS seed
WHERE NOT EXISTS (
    SELECT 1
    FROM [AnalisisOpinionesDB].dbo.Opiniones AS existing
    WHERE existing.ProductId = seed.ProductId
        AND existing.CustomerId = seed.CustomerId
        AND existing.Comment = seed.Comment
        AND existing.Rating = seed.Rating
        AND existing.CreatedAt = seed.CreatedAt
);

COMMIT TRANSACTION;
