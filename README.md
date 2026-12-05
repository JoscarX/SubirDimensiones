# AnalisisOpiniones

Práctica ETL de opiniones sobre productos. La API ASP.NET Core ofrece comentarios de ejemplo en memoria y documentación con Swagger. La consola .NET 8 usa CsvHelper, Microsoft.Data.SqlClient, HttpClient y System.Text.Json. El proyecto de pruebas usa xUnit.

## Preparar SQL Server

Conéctate en SSMS a `(localdb)\MSSQLLocalDB` o a la instancia configurada en la consola.

1. Para preparar el origen SQL, ejecuta `sql/database.sql` si falta `AnalisisOpinionesDB`. Ejecuta `sql/datos.sql` para completar sus 20 reseñas de demostración. El script agrega las filas faltantes.
2. Para crear un almacén nuevo, ejecuta `sql/datawarehouse.sql`. Si ya tienes el almacén con las cuatro dimensiones, ejecuta `sql/fact_opiniones.sql` para agregar la tabla de hechos.
3. Revisa `ConnectionStrings:Opiniones` y `ConnectionStrings:DataWarehouse` en `AnalisisOpiniones.ETL/appsettings.json`. Puedes personalizarlas con las variables `ConnectionStrings__Opiniones` y `ConnectionStrings__DataWarehouse`.

Desde la carpeta de la solución:

```powershell
dotnet restore
dotnet build
dotnet test
dotnet run --project AnalisisOpiniones.Api
```

Abre [Swagger](http://localhost:5080/swagger) para consultar `GET /api/comments` y `GET /api/reviews`. El primero omite la calificación. Ambos funcionan con el catálogo en memoria de la API.

En otra terminal:

```powershell
dotnet run --project AnalisisOpiniones.ETL
```

## Extracción

La opción **1** extrae, en este orden, las encuestas CSV, las reseñas de SQL Server y los comentarios HTTP. Las tres fuentes son independientes. Por defecto, la URL configurada es `http://localhost:5080/api/comments`. Los archivos `csv.json`, `database.json` y `api.json` se guardan en `AnalisisOpiniones.ETL/bin/Debug/net8.0/Staging/`. Cambia esta ubicación con `Extraction:StagingPath` si corresponde. Con los datos de demostración se esperan 20 registros por archivo.

La consola identifica los archivos anteriores si falla una fuente. La opción **4** encadena extracción, dimensiones y hechos. Si una etapa falla, se detiene antes de la siguiente. La opción **0** devuelve el código de la última operación, 0 para éxito y 1 para error.

## Carga de dimensiones

La opción **2** carga los productos reales de `AnalisisOpinionesDB`, las tres fuentes, los tres sentimientos y las fechas distintas de los JSON. Las fechas se toman según el calendario del desfase original, con identificador numérico `AAAAMMDD`. La consola distingue registros insertados de existentes. Ejecuta `sql/verificar_dimensiones.sql` en SSMS para ver contenidos, conteos y duplicados.

## Carga de hechos

Usa la opción **3** si ya tienes los tres JSON y sus dimensiones. La opción **4** ejecuta el ETL completo y requiere que la API esté en ejecución. Un archivo faltante o con JSON mal formado cancela la carga antes de escribir hechos. Las filas inválidas o con claves dimensionales faltantes se omiten y se informa el motivo.

`FACT_OPINIONES` guarda una fila por opinión y conserva el identificador de origen, las cuatro claves dimensionales, la calificación opcional y la cantidad fija de 1. La combinación de fuente e identificador evita duplicados. Las opiniones del endpoint de comentarios mantienen su calificación en `NULL`. Un error de SQL revierte la carga de hechos de esa ejecución.

La clasificación usa palabras completas en minúsculas, sin acentos. Cada palabra positiva suma un punto y cada negativa resta uno. Un total de cero produce **Neutral**. Es una regla básica que no interpreta negaciones ni contexto. El comentario se usa en memoria para aplicar la regla.

Ejecuta `sql/verificar_hechos.sql` para consultar el total, los duplicados, los conteos por dimensión y el promedio por producto. El promedio usa solo las calificaciones disponibles. Para comprobar la repetibilidad, vuelve a elegir **3** con el mismo staging y verifica que inserte cero filas.

## Flujo ETL

```mermaid
flowchart LR
    CSV[Encuestas CSV] --> E[1. Extracción]
    SQL[(SQL Server de origen)] --> E
    API[API con opiniones en memoria] --> E
    E --> JSON[Tres archivos JSON]
    SQL --> D[2. Carga de dimensiones]
    JSON --> D
    D --> DW[(Dimensiones en el DW)]
    JSON --> H[3. Validación y carga de hechos]
    DW --> H
    H --> F[(FACT_OPINIONES)]
```

## Validación realizada

En SQL Server LocalDB se comprobó tanto la instalación desde cero como la actualización del almacén existente. El proceso completo registró 4 productos, 3 fuentes, 3 sentimientos, 47 fechas y 60 hechos. Al repetir la carga de hechos se insertaron cero filas y se reconocieron 60 existentes. Las 20 opiniones de la API quedaron con calificación nula. También se probaron staging faltante, JSON inválido, filas omitidas y detención del proceso completo ante un fallo de extracción. Pasaron las 21 pruebas xUnit.
