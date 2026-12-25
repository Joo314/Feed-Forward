using FeedForward.DAL.Entities;

namespace FeedForward.DAL.Repositories;

public interface IAreaRepository : IGenericRepository<Area>
{
    Task<bool> NameTakenAsync(string nameAr, string nameEn, int exceptId);
    Task<PageData<Area>> GetPageAsync(bool? isActive, int page, int pageSize);
}
