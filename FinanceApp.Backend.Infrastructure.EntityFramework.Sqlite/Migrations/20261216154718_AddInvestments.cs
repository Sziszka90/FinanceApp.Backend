using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class AddInvestments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "OpeningBalance",
                table: "User",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.CreateTable(
                name: "InvestmentInstrument",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CompanyName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Exchange = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Sector = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Cik = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestmentInstrument", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstrumentDailyPrice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TradingDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Open = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    High = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Low = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Close = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Volume = table.Column<long>(type: "INTEGER", nullable: false),
                    IsSplitAdjusted = table.Column<bool>(type: "INTEGER", nullable: false),
                    DataSource = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    RetrievedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstrumentDailyPrice", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstrumentDailyPrice_InvestmentInstrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "InvestmentInstrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvestmentAnalysis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BenchmarkSymbol = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AnalysisPeriod = table.Column<string>(type: "TEXT", maxLength: 4, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ResultJson = table.Column<string>(type: "TEXT", nullable: true),
                    InputSnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    ModelConfigurationJson = table.Column<string>(type: "TEXT", nullable: true),
                    SkillVersionsJson = table.Column<string>(type: "TEXT", nullable: true),
                    ErrorMessage = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    WorkflowThreadId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestmentAnalysis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvestmentAnalysis_InvestmentInstrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "InvestmentInstrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvestmentAnalysis_User_UserId",
                        column: x => x.UserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvestmentWatchlistItem",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestmentWatchlistItem", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvestmentWatchlistItem_InvestmentInstrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "InvestmentInstrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvestmentWatchlistItem_User_UserId",
                        column: x => x.UserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InstrumentDailyPrice_InstrumentId_TradingDate",
                table: "InstrumentDailyPrice",
                columns: new[] { "InstrumentId", "TradingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_InstrumentDailyPrice_InstrumentId_TradingDate_IsSplitAdjusted",
                table: "InstrumentDailyPrice",
                columns: new[] { "InstrumentId", "TradingDate", "IsSplitAdjusted" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvestmentAnalysis_InstrumentId",
                table: "InvestmentAnalysis",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_InvestmentAnalysis_UserId_Created",
                table: "InvestmentAnalysis",
                columns: new[] { "UserId", "Created" });

            migrationBuilder.CreateIndex(
                name: "IX_InvestmentInstrument_Symbol",
                table: "InvestmentInstrument",
                column: "Symbol",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvestmentWatchlistItem_InstrumentId",
                table: "InvestmentWatchlistItem",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_InvestmentWatchlistItem_UserId_InstrumentId",
                table: "InvestmentWatchlistItem",
                columns: new[] { "UserId", "InstrumentId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstrumentDailyPrice");

            migrationBuilder.DropTable(
                name: "InvestmentAnalysis");

            migrationBuilder.DropTable(
                name: "InvestmentWatchlistItem");

            migrationBuilder.DropTable(
                name: "InvestmentInstrument");

            migrationBuilder.AlterColumn<decimal>(
                name: "OpeningBalance",
                table: "User",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "TEXT",
                oldPrecision: 18,
                oldScale: 2);
        }
    }
}
