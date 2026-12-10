using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeedForward.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AdminMoneyPayouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Settlements");

            migrationBuilder.AddColumn<string>(
                name: "PayoutIssuer",
                table: "Restaurants",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutWallet",
                table: "Restaurants",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutIssuer",
                table: "DeliveryProviders",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutWallet",
                table: "DeliveryProviders",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Payouts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PayeeType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RestaurantId = table.Column<int>(type: "int", nullable: true),
                    ProviderId = table.Column<int>(type: "int", nullable: true),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    DeliveryId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WalletNumber = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: true),
                    GatewayRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payouts", x => x.Id);
                    table.CheckConstraint("CK_Payouts_AmountPositive", "[Amount] > 0");
                    table.CheckConstraint("CK_Payouts_PayeeMatchesType", "([PayeeType] = 'Restaurant' AND [RestaurantId] IS NOT NULL AND [ProviderId] IS NULL) OR ([PayeeType] = 'DeliveryProvider' AND [ProviderId] IS NOT NULL AND [RestaurantId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Payouts_Deliveries_DeliveryId",
                        column: x => x.DeliveryId,
                        principalTable: "Deliveries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payouts_DeliveryProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "DeliveryProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payouts_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payouts_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_DeliveryId",
                table: "Payouts",
                column: "DeliveryId");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_OrderId",
                table: "Payouts",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_ProviderId",
                table: "Payouts",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_RestaurantId",
                table: "Payouts",
                column: "RestaurantId");

            migrationBuilder.CreateIndex(
                name: "IX_Payouts_Status_DueAt",
                table: "Payouts",
                columns: new[] { "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "UX_Payouts_IdempotencyKey",
                table: "Payouts",
                column: "IdempotencyKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Payouts");

            migrationBuilder.DropColumn(
                name: "PayoutIssuer",
                table: "Restaurants");

            migrationBuilder.DropColumn(
                name: "PayoutWallet",
                table: "Restaurants");

            migrationBuilder.DropColumn(
                name: "PayoutIssuer",
                table: "DeliveryProviders");

            migrationBuilder.DropColumn(
                name: "PayoutWallet",
                table: "DeliveryProviders");

            migrationBuilder.CreateTable(
                name: "Settlements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<int>(type: "int", nullable: false),
                    ProviderId = table.Column<int>(type: "int", nullable: true),
                    RestaurantId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PaidAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PayeeType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settlements", x => x.Id);
                    table.CheckConstraint("CK_Settlements_PayeeMatchesType", "([PayeeType] = 'Restaurant' AND [RestaurantId] IS NOT NULL AND [ProviderId] IS NULL) OR ([PayeeType] = 'DeliveryProvider' AND [ProviderId] IS NOT NULL AND [RestaurantId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Settlements_DeliveryProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "DeliveryProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Settlements_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Settlements_Users_AdminId",
                        column: x => x.AdminId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_AdminId",
                table: "Settlements",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_ProviderId",
                table: "Settlements",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Settlements_RestaurantId",
                table: "Settlements",
                column: "RestaurantId");
        }
    }
}
