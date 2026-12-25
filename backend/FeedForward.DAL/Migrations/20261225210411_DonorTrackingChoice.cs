using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeedForward.DAL.Migrations
{
    /// <inheritdoc />
    public partial class DonorTrackingChoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "KeptByPlatformAt",
                table: "Orders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TrackDelivery",
                table: "Orders",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KeptByPlatformAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TrackDelivery",
                table: "Orders");
        }
    }
}
