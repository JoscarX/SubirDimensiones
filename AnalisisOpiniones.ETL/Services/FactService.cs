using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AnalisisOpiniones.ETL.Models;
using Microsoft.Data.SqlClient;

namespace AnalisisOpiniones.ETL.Services
{
    public sealed class FactService
    {
        private const int MaxOriginIdLength = 100;

        private const string InsertFact = """
            DECLARE @ProductKey INT = (SELECT ProductoId FROM dbo.DIM_PRODUCTOS WHERE ProductoOrigenId = @ProductId);
            DECLARE @SourceKey INT = (SELECT FuenteId FROM dbo.DIM_FUENTES WHERE Nombre = @Source);
            DECLARE @SentimentKey INT = (SELECT SentimientoId FROM dbo.DIM_SENTIMIENTOS WHERE Nombre = @Sentiment);
            DECLARE @DateKey INT = (SELECT FechaId FROM dbo.DIM_FECHAS WHERE Fecha = @Date);

            IF @ProductKey IS NULL
                SELECT N'Producto sin dimensión';
            ELSE IF @SourceKey IS NULL
                SELECT N'Fuente sin dimensión';
            ELSE IF @SentimentKey IS NULL
                SELECT N'Sentimiento sin dimensión';
            ELSE IF @DateKey IS NULL
                SELECT N'Fecha sin dimensión';
            ELSE IF EXISTS
            (
                SELECT 1
                FROM dbo.FACT_OPINIONES WITH (UPDLOCK, HOLDLOCK)
                WHERE FuenteKey = @SourceKey AND OpinionOrigenId = @OriginId
            )
                SELECT N'Existente';
            ELSE
            BEGIN
                INSERT INTO dbo.FACT_OPINIONES
                    (OpinionOrigenId, ProductoKey, FuenteKey, SentimientoKey, FechaKey, Calificacion, Cantidad)
                VALUES (@OriginId, @ProductKey, @SourceKey, @SentimentKey, @DateKey, @Rating, 1);

                SELECT N'Insertada';
            END;
            """;

        private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

        private static readonly HashSet<string> _positiveWords = new()
        {
            "excelente", "bueno", "buena", "bien", "recomendado", "recomendada",
            "satisfecho", "satisfecha", "comodo", "comoda", "adecuado", "adecuada",
            "facil", "firme", "estable", "util"
        };

        private static readonly HashSet<string> _negativeWords = new()
        {
            "malo", "mala", "mal", "defectuoso", "defectuosa", "decepcionado", "decepcionada",
            "falla", "fallar", "fallo", "problema", "problemas", "incomodo", "incomoda", "caro", "cara"
        };

        private readonly string _warehouseConnection;

        public FactService(string warehouseConnection)
        {
            _warehouseConnection = warehouseConnection;
        }

        public async Task LoadAsync(string stagingPath)
        {
            var omissions = new Dictionary<string, int>();
            var opinions = await ReadStagingAsync(stagingPath, omissions);

            await using var warehouse = new SqlConnection(_warehouseConnection);
            await warehouse.OpenAsync();

            await using var transaction = (SqlTransaction)await warehouse.BeginTransactionAsync();
            await CheckDimensionsAsync(warehouse, transaction);

            using var command = new SqlCommand(InsertFact, warehouse, transaction);
            var originId = command.Parameters.Add("@OriginId", SqlDbType.NVarChar, MaxOriginIdLength);
            var productId = command.Parameters.Add("@ProductId", SqlDbType.Int);
            var sourceName = command.Parameters.Add("@Source", SqlDbType.NVarChar, 30);
            var sentiment = command.Parameters.Add("@Sentiment", SqlDbType.NVarChar, 30);
            var date = command.Parameters.Add("@Date", SqlDbType.Date);
            var rating = command.Parameters.Add("@Rating", SqlDbType.Int);

            var inserted = 0;
            var existing = 0;

            foreach (var item in opinions)
            {
                var opinion = item.Opinion;
                originId.Value = opinion.Id!.Trim();
                productId.Value = opinion.ProductId;
                sourceName.Value = item.Source;
                sentiment.Value = ClassifySentiment(opinion.Comment);
                date.Value = DimensionService.GetCalendarDate(opinion.CreatedAt!.Value).ToDateTime(TimeOnly.MinValue);
                rating.Value = opinion.Rating.HasValue ? opinion.Rating.Value : DBNull.Value;

                var result = await command.ExecuteScalarAsync() as string
                    ?? throw new InvalidOperationException("SQL Server no devolvió el resultado de la inserción.");

                switch (result)
                {
                    case "Insertada":
                        inserted++;
                        break;
                    case "Existente":
                        existing++;
                        break;
                    default:
                        AddOmission(omissions, result);
                        break;
                }
            }

            await transaction.CommitAsync();
            PrintSummary(inserted, existing, omissions);
        }

        public static string? ValidateOpinion(Opinion? opinion)
        {
            if (opinion is null)
            {
                return "Opinión inválida";
            }

            if (string.IsNullOrWhiteSpace(opinion.Id) || opinion.Id.Trim().Length > MaxOriginIdLength)
            {
                return "Identificador de origen inválido";
            }

            if (opinion.ProductId <= 0)
            {
                return "Identificador de producto inválido";
            }

            if (!opinion.CreatedAt.HasValue)
            {
                return "Fecha inválida o ausente";
            }

            if (string.IsNullOrWhiteSpace(opinion.Comment) || opinion.Comment.Length > 2000)
            {
                return "Comentario inválido";
            }

            if (opinion.Rating is < 1 or > 5)
            {
                return "Calificación fuera del rango de 1 a 5";
            }

            return null;
        }

        public static string ClassifySentiment(string comment)
        {
            var normalized = new StringBuilder();
            foreach (var character in comment.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                {
                    normalized.Append(character);
                }
            }

            var score = 0;
            foreach (Match word in Regex.Matches(normalized.ToString(), @"[\p{L}]+"))
            {
                if (_positiveWords.Contains(word.Value))
                {
                    score++;
                }
                else if (_negativeWords.Contains(word.Value))
                {
                    score--;
                }
            }

            if (score > 0)
            {
                return "Positivo";
            }

            return score < 0 ? "Negativo" : "Neutral";
        }

        private static async Task CheckDimensionsAsync(SqlConnection warehouse, SqlTransaction transaction)
        {
            const string query = """
                IF OBJECT_ID(N'dbo.FACT_OPINIONES', N'U') IS NULL
                    THROW 50001, N'Falta FACT_OPINIONES. Ejecute el script SQL de instalación correspondiente.', 1;

                IF OBJECT_ID(N'dbo.DIM_PRODUCTOS', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.DIM_FUENTES', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.DIM_SENTIMIENTOS', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.DIM_FECHAS', N'U') IS NULL
                    THROW 50002, N'Faltan tablas dimensionales en el Data Warehouse.', 1;

                IF NOT EXISTS (SELECT 1 FROM dbo.DIM_FUENTES)
                    OR NOT EXISTS (SELECT 1 FROM dbo.DIM_SENTIMIENTOS)
                    THROW 50003, N'Ejecute primero la carga de dimensiones.', 1;
                """;

            using var command = new SqlCommand(query, warehouse, transaction);
            await command.ExecuteNonQueryAsync();
        }

        private static async Task<List<(string Source, Opinion Opinion)>> ReadStagingAsync(
            string stagingPath,
            Dictionary<string, int> omissions)
        {
            (string FileName, string Source)[] inputs =
            {
                ("csv.json", "CSV"),
                ("database.json", "SQL Server"),
                ("api.json", "Web API")
            };

            var opinions = new List<(string Source, Opinion Opinion)>();

            foreach (var input in inputs)
            {
                var path = Path.Combine(stagingPath, input.FileName);

                try
                {
                    await using var stream = File.OpenRead(path);
                    using var document = await JsonDocument.ParseAsync(stream);

                    if (document.RootElement.ValueKind != JsonValueKind.Array)
                    {
                        throw new InvalidDataException($"{input.FileName} debe contener un arreglo de opiniones.");
                    }

                    foreach (var row in document.RootElement.EnumerateArray())
                    {
                        AddOpinion(row, input.Source, opinions, omissions);
                    }
                }
                catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
                {
                    throw new InvalidDataException($"Falta {input.FileName}. Ejecute primero la extracción.", error);
                }
                catch (JsonException error)
                {
                    throw new InvalidDataException($"El archivo {input.FileName} contiene JSON inválido.", error);
                }
            }

            return opinions;
        }

        private static void AddOpinion(
            JsonElement row,
            string source,
            List<(string Source, Opinion Opinion)> opinions,
            Dictionary<string, int> omissions)
        {
            Opinion? opinion;
            try
            {
                opinion = row.Deserialize<Opinion>(_jsonOptions);
            }
            catch (JsonException)
            {
                AddOmission(omissions, "Campos con formato inválido");
                return;
            }

            var reason = ValidateOpinion(opinion);
            if (reason is not null)
            {
                AddOmission(omissions, reason);
                return;
            }

            opinions.Add((source, opinion!));
        }

        private static void AddOmission(Dictionary<string, int> omissions, string reason)
        {
            omissions.TryGetValue(reason, out var count);
            omissions[reason] = count + 1;
        }

        private static void PrintSummary(int inserted, int existing, Dictionary<string, int> omissions)
        {
            var skipped = omissions.Values.Sum();

            Console.WriteLine($"Opiniones procesadas: {inserted + existing + skipped}");
            Console.WriteLine($"Opiniones insertadas: {inserted}");
            Console.WriteLine($"Opiniones existentes: {existing}");
            Console.WriteLine($"Opiniones omitidas: {skipped}");

            foreach (var reason in omissions)
            {
                Console.WriteLine($"- {reason.Key}: {reason.Value}");
            }
        }
    }
}
