using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FeedForward.DAL.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlatformFee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Owner decision 2026-12-25: the platform takes nothing. FeeSettings is insert-only, so the current row is
            // copied with 0 %. A new database has no row yet; the seed adds one with 0 %.
            migrationBuilder.Sql(@"
INSERT INTO FeeSettings (DeliveryPercent, PlatformPercent, GatewayPercent, GatewayFixed, DeliveryBasePoints, DeliveryPointsPerKm,
    DeliveryMinPoints, DeliveryMaxPoints, PointValue, MaxReassignAttempts, PaymentTimeoutMin, AcceptTimeoutMin, PickupTimeoutMin,
    DeliveryTimeoutMin, EffectiveFrom, CreatedByAdminId)
SELECT DeliveryPercent, 0, GatewayPercent, GatewayFixed, DeliveryBasePoints, DeliveryPointsPerKm,
    DeliveryMinPoints, DeliveryMaxPoints, PointValue, MaxReassignAttempts, PaymentTimeoutMin, AcceptTimeoutMin, PickupTimeoutMin,
    DeliveryTimeoutMin, SYSDATETIMEOFFSET(), NULL
FROM (SELECT TOP 1 * FROM FeeSettings WHERE EffectiveFrom <= SYSDATETIMEOFFSET() ORDER BY EffectiveFrom DESC, Id DESC) AS f
WHERE f.PlatformPercent <> 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The older rows are kept, so there is nothing to undo in the data.
        }
    }
}
