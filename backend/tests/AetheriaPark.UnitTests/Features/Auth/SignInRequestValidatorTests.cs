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
            .WithErrorMessage("El usuario es obligatorio.");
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
            .WithErrorMessage("La contraseña es obligatoria.");
        result.ShouldNotHaveValidationErrorFor(r => r.Username);
    }

    [Fact]
    public void Validate_UsernameTooLong_ReturnsUsernameError()
    {
        // Arrange
        SignInRequest request = new(new string('a', 51), "secret");

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Username)
            .WithErrorMessage("El usuario es demasiado largo.");
        result.ShouldNotHaveValidationErrorFor(r => r.Password);
    }

    [Fact]
    public void Validate_UsernameAtMaxLength_HasNoErrors()
    {
        // Arrange
        SignInRequest request = new(new string('a', 50), "secret");

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_PasswordTooLong_ReturnsPasswordError()
    {
        // Arrange
        SignInRequest request = new("admin", new string('a', 129));

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(r => r.Password)
            .WithErrorMessage("La contraseña es demasiado larga.");
        result.ShouldNotHaveValidationErrorFor(r => r.Username);
    }

    [Fact]
    public void Validate_PasswordAtMaxLength_HasNoErrors()
    {
        // Arrange
        SignInRequest request = new("admin", new string('a', 128));

        // Act
        TestValidationResult<SignInRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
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
