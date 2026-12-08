using Entities;

namespace Repository;

public interface IUserRepository
{
    Task<User> AddAsync(User entity);
    Task UpdateAsync(User entity);
    Task DeleteAsync(long id);
    Task<User> GetSingleByIdAsync(long id);
    IQueryable<User> GetMany();

    Task<User> GetByEmailAsync(string email);

    Task<bool> EmailAlreadyExistsAsync(string email);
    
    Task<List<User>> GetManyByIdsAsync(IEnumerable<long> ids);
}