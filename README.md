# AnalisisOpiniones

Práctica de ETL en .NET 8. Lee opiniones de un CSV, SQL Server y una API, y carga las dimensiones y los hechos en SQL Server.

## Cómo ejecutarlo

1. En SSMS, ejecuta [database.sql](sql/database.sql) si aún no tienes la base de origen. Luego ejecuta [datos.sql](sql/datos.sql) para cargar los ejemplos.
2. Ejecuta [datawarehouse.sql](sql/datawarehouse.sql) para crear el almacén. Si ya tienes el almacén con las dimensiones, usa [fact_opiniones.sql](sql/fact_opiniones.sql).
3. Si usas una instancia distinta de LocalDB, cambia las conexiones en `AnalisisOpiniones.ETL/appsettings.json`.
4. Inicia la API con `dotnet run --project AnalisisOpiniones.Api`.
5. En otra terminal, ejecuta `dotnet run --project AnalisisOpiniones.ETL` y elige **4** para correr el proceso completo.

Los JSON quedan en `AnalisisOpiniones.ETL/bin/Debug/net8.0/Staging/`. Con los datos de ejemplo se cargan 60 opiniones. Si repites la carga, no se duplican.

Puedes revisar los resultados con [verificar_hechos.sql](sql/verificar_hechos.sql) y ejecutar las pruebas con `dotnet test`.
