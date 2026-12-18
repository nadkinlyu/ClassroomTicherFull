using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartUniversity.DocumentImport.Api.Migrations
{
    /// <inheritdoc />
    public partial class FacultySessionTemplate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.UpdateData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "ParserType" },
                values: new object[] { "Постоянный бланк учебно-экзаменационной сессии: день и дата, номер пары, для каждой группы колонки предмета и аудитории.", "Сессия факультета", "FacultySession" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "RecognitionTemplates",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Description", "Name", "ParserType" },
                values: new object[] { "Занятия на конкретные календарные даты. Пустая ячейка даты наследует дату объединённой ячейки.", "Даты", "Dated" });

            migrationBuilder.InsertData(
                table: "RecognitionTemplates",
                columns: new[] { "Id", "Configuration", "Description", "IsActive", "Name", "ParserType" },
                values: new object[,]
                {
                    { 2, "{}", "Дни недели без календарных дат. Период задаёт пользователь при запуске.", true, "Неделя", "Weekly" },
                    { 3, "{}", "Чередование недель от даты AcademicWeekStart сервиса Schedule, не от чётности календарной недели.", true, "Числитель и знаменатель", "Parity" },
                    { 4, "{}", "Каждый столбец заголовка — учебная группа, в ячейке предмет, вид, преподаватель и аудитория.", true, "Группы по столбцам", "ColumnGroups" },
                    { 5, "{}", "Экзамены, зачёты и консультации на конкретные даты.", true, "Сессия", "Session" }
                });
        }
    }
}
