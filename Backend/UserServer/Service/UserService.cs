using DTO.User;
using Entities;
using Mapper;
using Microsoft.EntityFrameworkCore;
using Repository;
using Service.Interface;

namespace Service;

public class UserService(IUserRepository userRepo) : IUserService
{
    public async Task<UserResponse> GetUserByIdAsync(long id)
    {
        var user = await userRepo.GetSingleByIdAsync(id);

        return UserMapper.ToDto(user);
    }
}