using System.Text.Json;
using AnalisisOpiniones.ETL.Models;
using AnalisisOpiniones.ETL.Services;
using CsvHelper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace AnalisisOpiniones.ETL
{
    internal static class Program
    {
        private static async Task<int> Main()
        {
            try
            {
                return await ExecuteAsync();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException
                or ArgumentException or InvalidDataException or FormatException)
            {
                Console.WriteLine($"Error de configuración: {error.Message}");
                return 1;
            }
        }

        private static async Task<int> ExecuteAsync()
        {
            var folder = AppContext.BaseDirectory;
            var configuration = new ConfigurationBuilder()
                .SetBasePath(folder)
                .AddJsonFile("appsettings.json")
                .AddEnvironmentVariables()
                .Build();

            var settings = configuration.GetSection("Extraction");
            var stagingPath = Path.GetFullPath(settings["StagingPath"] ?? "Staging", folder);
            var sourceConnection = configuration.GetConnectionString("Opiniones") ?? "";
            var warehouseConnection = configuration.GetConnectionString("DataWarehouse") ?? "";
            var exitCode = 0;

            while (true)
            {
                PrintMenu();

                var option = Console.ReadLine();
                switch (option?.Trim())
                {
                    case null:
                    case "0":
                        return exitCode;
                    case "1":
                        exitCode = await ExtractOpinionsAsync(settings, folder, stagingPath, sourceConnection);
                        break;
                    case "2":
                        exitCode = await LoadDimensionsAsync(sourceConnection, warehouseConnection, stagingPath);
                        break;
                    case "3":
                        exitCode = await LoadFactsAsync(warehouseConnection, stagingPath);
                        break;
                    case "4":
                        exitCode = await RunCompleteAsync(settings, folder, stagingPath, sourceConnection, warehouseConnection);
                        break;
                    default:
                        Console.WriteLine("Opción no válida.");
                        break;
                }
            }
        }

        private static void PrintMenu()
        {
            Console.WriteLine("\nANÁLISIS DE OPINIONES");
            Console.WriteLine("\n1. Extraer datos");
            Console.WriteLine("2. Cargar dimensiones");
            Console.WriteLine("3. Cargar tabla de hechos");
            Console.WriteLine("4. Ejecutar proceso ETL completo");
            Console.WriteLine("0. Salir");
            Console.Write("\nSeleccione una opción: ");
        }

        private static async Task<int> RunCompleteAsync(
            IConfiguration settings,
            string folder,
            string stagingPath,
            string sourceConnection,
            string warehouseConnection)
        {
            var extraction = await ExtractOpinionsAsync(settings, folder, stagingPath, sourceConnection);
            if (extraction != 0)
            {
                Console.WriteLine("Carga de dimensiones y hechos omitida por errores de extracción.");
                return extraction;
            }

            var dimensions = await LoadDimensionsAsync(sourceConnection, warehouseConnection, stagingPath);
            if (dimensions != 0)
            {
                Console.WriteLine("Carga de hechos omitida por errores en las dimensiones.");
                return dimensions;
            }

            return await LoadFactsAsync(warehouseConnection, stagingPath);
        }

        private static async Task<int> LoadFactsAsync(string warehouseConnection, string stagingPath)
        {
            Console.WriteLine("\nCARGA DE HECHOS");

            try
            {
                var facts = new FactService(warehouseConnection);
                await facts.LoadAsync(stagingPath);

                Console.WriteLine("Carga de hechos finalizada.");
                return 0;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException
                or InvalidDataException or SqlException or ArgumentException or InvalidOperationException)
            {
                Console.WriteLine($"Error en la carga de hechos: {error.Message}");
                return 1;
            }
        }

        private static async Task<int> ExtractOpinionsAsync(
            IConfiguration settings,
            string folder,
            string stagingPath,
            string sourceConnection)
        {
            using var httpClient = new HttpClient();
            var csv = new CsvService();
            var database = new DatabaseService(sourceConnection);
            var api = new ApiService(httpClient);
            var json = new JsonService(stagingPath);

            Console.WriteLine("EXTRACCIÓN DE OPINIONES");

            var csvCount = await ExtractAsync("CSV", "csv.json", json,
                () => csv.ExtractAsync(Path.GetFullPath(settings["CsvPath"] ?? "Samples/encuestas.csv", folder)));

            var databaseCount = await ExtractAsync("SQL Server", "database.json", json, database.ExtractAsync);

            var apiCount = await ExtractAsync("API", "api.json", json,
                () => api.ExtractAsync(settings["ApiUrl"] ?? ""));

            Console.WriteLine("\nRESUMEN FINAL");
            PrintResult("CSV", csvCount);
            PrintResult("SQL Server", databaseCount);
            PrintResult("API", apiCount);

            var total = (csvCount ?? 0) + (databaseCount ?? 0) + (apiCount ?? 0);
            Console.WriteLine($"Total de registros guardados: {total}");

            var success = csvCount.HasValue && databaseCount.HasValue && apiCount.HasValue;
            Console.WriteLine(success ? "Proceso finalizado correctamente." : "Proceso finalizado con errores.");

            return success ? 0 : 1;
        }

        private static async Task<int> LoadDimensionsAsync(
            string sourceConnection,
            string warehouseConnection,
            string stagingPath)
        {
            Console.WriteLine("\nCARGA DE DIMENSIONES");

            try
            {
                var dimensions = new DimensionService(sourceConnection, warehouseConnection);
                var results = await dimensions.LoadAsync(stagingPath);

                foreach (var result in results)
                {
                    var total = result.Inserted + result.Existing;
                    Console.WriteLine(
                        $"{result.Name}: {total} registros ({result.Inserted} insertados, {result.Existing} existentes)");
                }

                Console.WriteLine("Carga finalizada correctamente.");
                return 0;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException
                or InvalidDataException or SqlException or ArgumentException or InvalidOperationException)
            {
                Console.WriteLine($"Error en la carga de dimensiones: {error.Message}");
                return 1;
            }
        }

        private static async Task<int?> ExtractAsync(
            string source,
            string fileName,
            JsonService json,
            Func<Task<List<Opinion>>> extract)
        {
            Console.WriteLine($"\n{source}");

            try
            {
                var opinions = await extract();
                Console.WriteLine($"Registros extraídos: {opinions.Count}");

                var path = await json.SaveAsync(opinions, fileName);
                Console.WriteLine($"Archivo: {path}");

                return opinions.Count;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException
                or InvalidDataException or CsvHelperException or SqlException or HttpRequestException
                or JsonException or OperationCanceledException or ArgumentException or InvalidOperationException)
            {
                Console.WriteLine($"Error en {source}: {error.Message}");

                if (json.HasPreviousFile(fileName))
                {
                    Console.WriteLine($"{fileName} se conserva de una ejecución anterior.");
                }

                return null;
            }
        }

        private static void PrintResult(string source, int? count)
        {
            Console.WriteLine(count.HasValue ? $"{source}: {count} registros" : $"{source}: error, sin salida nueva");
        }
    }
}
