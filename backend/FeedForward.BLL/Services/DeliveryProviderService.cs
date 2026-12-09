using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.DTOs.Profiles;
using FeedForward.BLL.Interfaces;
using FeedForward.BLL.Mapping;
using FeedForward.DAL.Repositories;

namespace FeedForward.BLL.Services;

// FR-04.2: a provider reads and edits only its own profile. The location itself is never stored here:
// with LocationConsent it is read at offer time (cycle 2).
public class DeliveryProviderService : IDeliveryProviderService
{
    private readonly IDeliveryProviderRepository _providerRepository;

    public DeliveryProviderService(IDeliveryProviderRepository providerRepository) => _providerRepository = providerRepository;

    public async Task<ServiceResult<DeliveryProviderResponse>> GetMineAsync(int userId)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        return provider == null
            ? ServiceResult<DeliveryProviderResponse>.NotFound()
            : ServiceResult<DeliveryProviderResponse>.Success(provider.ToResponse());
    }

    public async Task<ServiceResult<DeliveryProviderResponse>> UpdateMineAsync(int userId, UpdateDeliveryProviderRequest request)
    {
        var provider = await _providerRepository.GetByUserIdAsync(userId);
        if (provider == null)
            return ServiceResult<DeliveryProviderResponse>.NotFound();

        provider.VehicleType = request.VehicleType!.Value;
        provider.LocationConsent = request.LocationConsent!.Value;
        await _providerRepository.SaveChangesAsync();

        return ServiceResult<DeliveryProviderResponse>.Success(provider.ToResponse());
    }
}
