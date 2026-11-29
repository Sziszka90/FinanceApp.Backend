using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Mssql.Migrations;

public partial class AddSavedPurchasePlans : Migration
{
  protected override void Up(MigrationBuilder migrationBuilder)
  {
    migrationBuilder.CreateTable(
      name: "SavedPurchasePlan",
      columns: table => new
      {
        Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
        Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
        Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
        PlanJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
        SourceCorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
        UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
      },
      constraints: table =>
      {
        table.PrimaryKey("PK_SavedPurchasePlan", row => row.Id);
        table.ForeignKey("FK_SavedPurchasePlan_User_UserId", row => row.UserId, "User", "Id",
          onDelete: ReferentialAction.Restrict);
      });

    migrationBuilder.CreateIndex(
      name: "IX_SavedPurchasePlan_UserId_Created",
      table: "SavedPurchasePlan",
      columns: new[] { "UserId", "Created" });

    migrationBuilder.CreateIndex(
      name: "IX_SavedPurchasePlan_UserId_SourceCorrelationId",
      table: "SavedPurchasePlan",
      columns: new[] { "UserId", "SourceCorrelationId" },
      unique: true);
  }

  protected override void Down(MigrationBuilder migrationBuilder)
  {
    migrationBuilder.DropTable(name: "SavedPurchasePlan");
  }
}
