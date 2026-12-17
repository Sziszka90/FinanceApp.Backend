using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceApp.Backend.Infrastructure.EntityFramework.Mssql.Migrations
{
    /// <inheritdoc />
    public partial class AddInvestments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvestmentInstrument",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Exchange = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Sector = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Cik = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestmentInstrument", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstrumentDailyPrice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TradingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Open = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    High = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Low = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Close = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    Volume = table.Column<long>(type: "bigint", nullable: false),
                    IsSplitAdjusted = table.Column<bool>(type: "bit", nullable: false),
                    DataSource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RetrievedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BenchmarkSymbol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AnalysisPeriod = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InputSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModelConfigurationJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SkillVersionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    WorkflowThreadId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Modified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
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
        }
    }
}
