namespace FeedForward.DAL.Repositories;

// Basic operations shared by every table. Add / Update / Delete only stage the change;
// SaveChangesAsync writes everything staged in this request at once (one transaction).
// No Unit of Work: every repository in the same request shares the same scoped AppDbContext.
public interface IGenericRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id);
    Task<List<T>> GetAllAsync();
    void Add(T entity);
    void Update(T entity);
    void Delete(T entity);
    Task<int> SaveChangesAsync();
}
