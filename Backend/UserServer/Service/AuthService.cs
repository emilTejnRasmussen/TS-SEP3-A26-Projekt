using DTO.Auth;
using Entities;
using Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Repository;
using Repository.Exceptions;
using Service.Interface;
using Services.Exceptions;

namespace Service;

public class AuthService(
    IUserRepository userRepo,
    IPasswordHasher<User> passwordHasher,
    ITokenService tokenService,
    ILogger<AuthService> logger) : IAuthService
{ 
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);

        await EnsureEmailDoesNotExistAsync(email);

        var user = new User(request.Name, email);

        user.HashedPassword = passwordHasher.HashPassword(user, request.Password);
        user.Location = request.Location;

        User createdUser;
        try
        {
            createdUser = await userRepo.AddAsync(user);
        }
        catch (DuplicateEmailException e)
        {
            throw new EmailAlreadyExistsException(e);
        }
        
        var createdUser = await userRepo.AddAsync(user);
        logger.LogInformation("User {UserId} registered", createdUser.Id);

        var token = tokenService.GenerateToken(createdUser);

        return new AuthResponse(token);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        User user;
        try
        {
            user = await userRepo.GetByEmailAsync(NormalizeEmail(request.Email));
        }
        catch (UserNotFoundException)
        {
            throw new InvalidCredentialsException();
        }

        EnsureValidPassword(user, request.Password);

        var token = tokenService.GenerateToken(user);
        logger.LogInformation("User {UserId} logged in", user.Id);

        return new AuthResponse(token);
    }

    private void EnsureValidPassword(User user, string password)
    {
        var result = passwordHasher.VerifyHashedPassword(
            user,
            user.HashedPassword,
            password
        );

        if (result == PasswordVerificationResult.Failed)
        {
            throw new InvalidCredentialsException();
        }
    }

    private async Task EnsureEmailDoesNotExistAsync(string email)
    {
        var emailAlreadyExists = await userRepo.EmailAlreadyExistsAsync(email);

        if (emailAlreadyExists)
        {
            throw new EmailAlreadyExistsException();
        }
    }

    // Emails are stored and looked up in one form, so "Anna@Example.com" and "anna@example.com" are the same account.
    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}