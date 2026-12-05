using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace AnalisisOpiniones.ETL.Services
{
    public sealed class DimensionService
    {
        private readonly string _sourceConnection;
        private readonly string _warehouseConnection;

        public DimensionService(string sourceConnection, string warehouseConnection)
        {
            _sourceConnection = sourceConnection;
            _warehouseConnection = warehouseConnection;
        }

        public async Task<(string Name, int Inserted, int Existing)[]> LoadAsync(string stagingPath)
        {
            var dates = await ReadDatesAsync(stagingPath);

            await using var warehouse = new SqlConnection(_warehouseConnection);
            await warehouse.OpenAsync();

            await using var transaction = (SqlTransaction)await warehouse.BeginTransactionAsync();

            var products = await LoadProductsAsync(warehouse, transaction);
            var sources = await LoadSourcesAsync(warehouse, transaction);
            var sentiments = await LoadSentimentsAsync(warehouse, transaction);
            var loadedDates = await LoadDatesAsync(warehouse, transaction, dates);

            await transaction.CommitAsync();

            return new[]
            {
                ("Productos", products.Inserted, products.Existing),
                ("Fuentes", sources.Inserted, sources.Existing),
                ("Sentimientos", sentiments.Inserted, sentiments.Existing),
                ("Fechas", loadedDates.Inserted, loadedDates.Existing)
            };
        }

        internal static DateOnly GetCalendarDate(DateTimeOffset createdAt)
        {
            return DateOnly.FromDateTime(createdAt.DateTime);
        }

        private async Task<(int Inserted, int Existing)> LoadProductsAsync(
            SqlConnection warehouse,
            SqlTransaction transaction)
        {
            const string select = "SELECT Id, Name FROM dbo.Productos ORDER BY Id;";
            const string insert = """
                INSERT INTO dbo.DIM_PRODUCTOS (ProductoOrigenId, Nombre)
                SELECT @ProductoOrigenId, @Nombre
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.DIM_PRODUCTOS WITH (UPDLOCK, HOLDLOCK)
                    WHERE ProductoOrigenId = @ProductoOrigenId
                );
                """;

            await using var source = new SqlConnection(_sourceConnection);
            await source.OpenAsync();

            await using var readCommand = new SqlCommand(select, source);
            await using var reader = await readCommand.ExecuteReaderAsync();

            using var writeCommand = new SqlCommand(insert, warehouse, transaction);
            var productId = writeCommand.Parameters.Add("@ProductoOrigenId", SqlDbType.Int);
            var name = writeCommand.Parameters.Add("@Nombre", SqlDbType.NVarChar, 120);

            var total = 0;
            var inserted = 0;

            while (await reader.ReadAsync())
            {
                productId.Value = reader.GetInt32(0);
                name.Value = reader.GetString(1);

                inserted += await writeCommand.ExecuteNonQueryAsync();
                total++;
            }

            return (inserted, total - inserted);
        }

        private static Task<(int Inserted, int Existing)> LoadSourcesAsync(
            SqlConnection warehouse,
            SqlTransaction transaction)
        {
            const string insert = """
                INSERT INTO dbo.DIM_FUENTES (Nombre)
                SELECT @Nombre
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.DIM_FUENTES WITH (UPDLOCK, HOLDLOCK)
                    WHERE Nombre = @Nombre
                );
                """;

            string[] names = { "CSV", "SQL Server", "Web API" };
            return LoadCatalogAsync(warehouse, transaction, insert, names);
        }

        private static Task<(int Inserted, int Existing)> LoadSentimentsAsync(
            SqlConnection warehouse,
            SqlTransaction transaction)
        {
            const string insert = """
                INSERT INTO dbo.DIM_SENTIMIENTOS (Nombre)
                SELECT @Nombre
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.DIM_SENTIMIENTOS WITH (UPDLOCK, HOLDLOCK)
                    WHERE Nombre = @Nombre
                );
                """;

            string[] names = { "Positivo", "Negativo", "Neutral" };
            return LoadCatalogAsync(warehouse, transaction, insert, names);
        }

        private static async Task<(int Inserted, int Existing)> LoadDatesAsync(
            SqlConnection warehouse,
            SqlTransaction transaction,
            SortedSet<DateOnly> dates)
        {
            const string insert = """
                INSERT INTO dbo.DIM_FECHAS (FechaId, Fecha, Dia, Mes, Anio)
                SELECT @FechaId, @Fecha, @Dia, @Mes, @Anio
                WHERE NOT EXISTS
                (
                    SELECT 1
                    FROM dbo.DIM_FECHAS WITH (UPDLOCK, HOLDLOCK)
                    WHERE Fecha = @Fecha
                );
                """;

            using var command = new SqlCommand(insert, warehouse, transaction);
            var dateId = command.Parameters.Add("@FechaId", SqlDbType.Int);
            var dateValue = command.Parameters.Add("@Fecha", SqlDbType.Date);
            var day = command.Parameters.Add("@Dia", SqlDbType.Int);
            var month = command.Parameters.Add("@Mes", SqlDbType.Int);
            var year = command.Parameters.Add("@Anio", SqlDbType.Int);

            var inserted = 0;

            foreach (var date in dates)
            {
                dateId.Value = date.Year * 10000 + date.Month * 100 + date.Day;
                dateValue.Value = date.ToDateTime(TimeOnly.MinValue);
                day.Value = date.Day;
                month.Value = date.Month;
                year.Value = date.Year;

                inserted += await command.ExecuteNonQueryAsync();
            }

            return (inserted, dates.Count - inserted);
        }

        private static async Task<(int Inserted, int Existing)> LoadCatalogAsync(
            SqlConnection warehouse,
            SqlTransaction transaction,
            string insert,
            string[] names)
        {
            using var command = new SqlCommand(insert, warehouse, transaction);
            var nameParameter = command.Parameters.Add("@Nombre", SqlDbType.NVarChar, 30);

            var inserted = 0;

            foreach (var name in names)
            {
                nameParameter.Value = name;
                inserted += await command.ExecuteNonQueryAsync();
            }

            return (inserted, names.Length - inserted);
        }

        private static async Task<SortedSet<DateOnly>> ReadDatesAsync(string stagingPath)
        {
            var dates = new SortedSet<DateOnly>();
            string[] files = { "csv.json", "database.json", "api.json" };

            foreach (var file in files)
            {
                var path = Path.Combine(stagingPath, file);

                try
                {
                    await using var stream = File.OpenRead(path);
                    using var document = await JsonDocument.ParseAsync(stream);

                    if (document.RootElement.ValueKind != JsonValueKind.Array)
                    {
                        throw new InvalidDataException($"{file} debe contener un arreglo de opiniones.");
                    }

                    foreach (var opinion in document.RootElement.EnumerateArray())
                    {
                        if (opinion.ValueKind == JsonValueKind.Object
                            && opinion.TryGetProperty("createdAt", out var value)
                            && value.ValueKind == JsonValueKind.String
                            && value.TryGetDateTimeOffset(out var createdAt))
                        {
                            dates.Add(GetCalendarDate(createdAt));
                        }
                    }
                }
                catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
                {
                    throw new InvalidDataException($"Falta {file}. Ejecute primero la extracción.", error);
                }
                catch (JsonException error)
                {
                    throw new InvalidDataException($"El archivo {file} no contiene opiniones JSON válidas.", error);
                }
            }

            return dates;
        }
    }
}
