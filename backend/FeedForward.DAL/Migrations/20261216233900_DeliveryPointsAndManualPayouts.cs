using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeedForward.DAL.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryPointsAndManualPayouts : Migration
    {
        /// <inheritdoc />
        // Delivery by distance, delivery points, held restaurant money and provider debts (owner decisions 2026-12-16).
        // Fee rows already saved get the seed values (15 points + 5 per km, 20-80 points, 1 point = 1 EGP).
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payouts_AmountPositive",
                table: "Payouts");

            migrationBuilder.AddColumn<int>(
                name: "Points",
                table: "Payouts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryPoints",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanceKm",
                table: "Orders",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DropoffAreaId",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PointValue",
                table: "Orders",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryBasePoints",
                table: "FeeSettings",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryMaxPoints",
                table: "FeeSettings",
                type: "int",
                nullable: false,
                defaultValue: 80);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryMinPoints",
                table: "FeeSettings",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryPointsPerKm",
                table: "FeeSettings",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 5m);

            migrationBuilder.AddColumn<decimal>(
                name: "PointValue",
                table: "FeeSettings",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payouts_AmountNotZero",
                table: "Payouts",
                sql: "[Amount] <> 0");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DropoffAreaId",
                table: "Orders",
                column: "DropoffAreaId");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Areas_DropoffAreaId",
                table: "Orders",
                column: "DropoffAreaId",
                principalTable: "Areas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Areas_DropoffAreaId",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payouts_AmountNotZero",
                table: "Payouts");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DropoffAreaId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "Payouts");

            migrationBuilder.DropColumn(
                name: "DeliveryPoints",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DistanceKm",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DropoffAreaId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PointValue",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryBasePoints",
                table: "FeeSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryMaxPoints",
                table: "FeeSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryMinPoints",
                table: "FeeSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryPointsPerKm",
                table: "FeeSettings");

            migrationBuilder.DropColumn(
                name: "PointValue",
                table: "FeeSettings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payouts_AmountPositive",
                table: "Payouts",
                sql: "[Amount] > 0");
        }
    }
}
