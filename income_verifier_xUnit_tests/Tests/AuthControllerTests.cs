using income_verifier.Controllers;
using income_verifier.DTOs.AppUser;
using income_verifier.Models;
using income_verifier_xUnit_tests.Fakes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace income_verifier_xUnit_tests.Tests;

public class AuthControllerTests
{
    private readonly FakeUserRepository _userRepo = new();
    private readonly PasswordHasher<User> _passwordHasher = new();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TestSecretKey_AtLeast32CharactersLong_12345!",
                ["Jwt:Issuer"] = "income-verifier-app"
            })
            .Build();

        _controller = new AuthController(config, _userRepo, _passwordHasher);
    }

    [Fact]
    public async Task Register_ShouldHashPassword_AndNotStorePlainText()
    {
        // Arrange
        var dto = new RegisterRequestDto
        {
            Username = "newuser",
            Password = "MySecretPassword123!",
            IsAdmin = false
        };

        // Act
        var result = await _controller.Register(dto);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        var savedUser = await _userRepo.GetByUsernameAsync("newuser");
        Assert.NotNull(savedUser);
        Assert.NotEqual(dto.Password, savedUser.Password);
        Assert.Equal(
            PasswordVerificationResult.Success,
            _passwordHasher.VerifyHashedPassword(savedUser, savedUser.Password, dto.Password));
    }

    [Fact]
    public async Task Register_ShouldReturnConflict_WhenUsernameAlreadyExists()
    {
        // Arrange
        var dto = new RegisterRequestDto { Username = "duplicate", Password = "Password123!", IsAdmin = false };
        await _controller.Register(dto);

        // Act
        var result = await _controller.Register(dto);

        // Assert
        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task Login_ShouldReturnOkWithToken_WhenCredentialsAreValid()
    {
        // Arrange
        await _controller.Register(new RegisterRequestDto
        {
            Username = "alice",
            Password = "ValidPassword123!",
            IsAdmin = true
        });

        // Act
        var result = await _controller.Login(new LoginRequestDto
        {
            Username = "alice",
            Password = "ValidPassword123!"
        });

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task Login_ShouldReturnUnauthorized_WhenPasswordIsIncorrect()
    {
        // Arrange
        await _controller.Register(new RegisterRequestDto
        {
            Username = "bob",
            Password = "CorrectPassword123!",
            IsAdmin = false
        });

        // Act
        var result = await _controller.Login(new LoginRequestDto
        {
            Username = "bob",
            Password = "WrongPassword!"
        });

        // Assert
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Theory]
    [InlineData("admin", "admin123", "AQAAAAIAAYagAAAAEDEyMzQ1Njc4OTBhYmNkZWYUn4HGTQzKYnyogQGX29zgqFnfUJa/+2Cu34690Co0fw==")]
    [InlineData("user", "user123", "AQAAAAIAAYagAAAAEGZlZGNiYTA5ODc2NTQzMjGDP4cFQV1sC2QRuX/+wU2mlJ0rrMNzowqxP7OZ7FV4Cw==")]
    public void SeededPasswordHashes_ShouldVerifyAgainstDemoPasswords(string username, string password, string hash)
    {
        var user = new User { Username = username, Password = hash };
        var result = _passwordHasher.VerifyHashedPassword(user, hash, password);
        Assert.NotEqual(PasswordVerificationResult.Failed, result);
    }
}
