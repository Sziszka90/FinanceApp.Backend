using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Sqlite.Migrations;

public partial class AddUserOpeningBalance : Migration
{
  protected override void Up(MigrationBuilder migrationBuilder)
  {
    migrationBuilder.AddColumn<decimal>(
      name: "OpeningBalance",
      table: "User",
      type: "decimal(18,2)",
      precision: 18,
      scale: 2,
      nullable: false,
      defaultValue: 0m);

    migrationBuilder.AddColumn<DateOnly>(
      name: "OpeningBalanceAsOf",
      table: "User",
      type: "TEXT",
      nullable: true);
  }

  protected override void Down(MigrationBuilder migrationBuilder)
  {
    migrationBuilder.DropColumn(name: "OpeningBalance", table: "User");
    migrationBuilder.DropColumn(name: "OpeningBalanceAsOf", table: "User");
  }
}
