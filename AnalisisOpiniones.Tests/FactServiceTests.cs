using AnalisisOpiniones.ETL.Models;
using AnalisisOpiniones.ETL.Services;

namespace AnalisisOpiniones.Tests
{
    public sealed class FactServiceTests
    {
        [Theory]
        [InlineData("EXCELENTE y cómodo.", "Positivo")]
        [InlineData("Llegó DEFECTUOSO y quedé decepcionado.", "Negativo")]
        [InlineData("Bueno, pero defectuoso.", "Neutral")]
        [InlineData("Llegó el martes y lo instalé.", "Neutral")]
        [InlineData("Maleta", "Neutral")]
        public void ClassifiesWholeWordsAndResolvesTies(string comment, string expected)
        {
            Assert.Equal(expected, FactService.ClassifySentiment(comment));
        }

        [Fact]
        public void AcceptsOpinionWithoutRating()
        {
            Assert.Null(FactService.ValidateOpinion(CreateOpinion()));
        }

        [Theory]
        [InlineData(null, 1, "Bien", 4, "Identificador de origen inválido")]
        [InlineData(" ", 1, "Bien", 4, "Identificador de origen inválido")]
        [InlineData("E-1", 0, "Bien", 4, "Identificador de producto inválido")]
        [InlineData("E-1", 1, " ", 4, "Comentario inválido")]
        [InlineData("E-1", 1, "Bien", 6, "Calificación fuera del rango de 1 a 5")]
        public void RejectsInvalidFields(string? id, int product, string comment, int rating, string reason)
        {
            var opinion = CreateOpinion() with { Id = id, ProductId = product, Comment = comment, Rating = rating };

            Assert.Equal(reason, FactService.ValidateOpinion(opinion));
        }

        [Fact]
        public void RejectsMissingDateAndOverlongIdentifier()
        {
            var opinion = CreateOpinion();

            Assert.Equal("Fecha inválida o ausente", FactService.ValidateOpinion(opinion with { CreatedAt = null }));
            Assert.Equal("Identificador de origen inválido", FactService.ValidateOpinion(opinion with
            {
                Id = new string('A', 101)
            }));
        }

        private static Opinion CreateOpinion()
        {
            var date = new DateTimeOffset(2026, 10, 1, 23, 30, 0, TimeSpan.FromHours(-3));
            return new Opinion("E-1", 1, "Bien", null, date);
        }
    }
}
