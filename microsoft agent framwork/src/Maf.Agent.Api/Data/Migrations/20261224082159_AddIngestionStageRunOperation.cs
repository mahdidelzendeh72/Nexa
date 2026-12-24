using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maf.Agent.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIngestionStageRunOperation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Operation",
                table: "IngestionStageRuns",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Ingest");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Operation",
                table: "IngestionStageRuns");
        }
    }
}
