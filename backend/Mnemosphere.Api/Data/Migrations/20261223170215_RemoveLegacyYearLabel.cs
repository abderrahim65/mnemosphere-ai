using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mnemosphere.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyYearLabel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "YearLabel",
                table: "Exhibits");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "YearLabel",
                table: "Exhibits",
                type: "character varying(48)",
                maxLength: 48,
                nullable: true);
        }
    }
}
