using AetheriaPark.Business.Features.Auth;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Auth;

public sealed class SignInRequestValidatorTests
{
    private readonly SignInRequestValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Validate_BlankUsername_ReturnsUsernameError(string username)
    {
        // Arrange
        SignInRequest request = new(username, "secret");

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Username)
            .WithErrorMessage("Username is required.");
        result.ShouldNotHaveValidationErrorFor(r => r.Password);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Validate_BlankPassword_ReturnsPasswordError(string password)
    {
        // Arrange
        SignInRequest request = new("admin", password);

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Password)
            .WithErrorMessage("Password is required.");
        result.ShouldNotHaveValidationErrorFor(r => r.Username);
    }

    [Fact]
    public void Validate_BothBlank_ReturnsBothErrors()
    {
        // Arrange
        SignInRequest request = new("", "");

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Username);
        result.ShouldHaveValidationErrorFor(r => r.Password);
        Assert.Equal(2, result.Errors.Count);
    }
}
