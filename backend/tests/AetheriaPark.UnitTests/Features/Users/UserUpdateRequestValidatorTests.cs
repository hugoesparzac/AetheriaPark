using AetheriaPark.Business.Features.Users;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Users;

public sealed class UserUpdateRequestValidatorTests
{
    private readonly UserUpdateRequestValidator _validator = new();

    public static IEnumerable<object?[]> InvalidValues()
    {
        yield return
        [
            nameof(UserUpdateRequest.Username),
            "   ",
            "El nombre de usuario es obligatorio.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Username),
            new string('a', 51),
            "El nombre de usuario no debe superar 50 caracteres.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            "Ab1!",
            "La contraseña debe tener al menos 8 caracteres.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            $"Aa1!{new string('a', 125)}",
            "La contraseña no debe superar 128 caracteres.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            "abcdefg1!",
            "La contraseña debe incluir al menos una letra mayúscula.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            "ABCDEFG1!",
            "La contraseña debe incluir al menos una letra minúscula.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            "Abcdefgh!",
            "La contraseña debe incluir al menos un número.",
        ];
        yield return
        [
            nameof(UserUpdateRequest.Password),
            "Abcdefg1",
            "La contraseña debe incluir al menos un carácter especial.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void UserUpdateRequestValidator_RejectsBlankUsernameAndWeakPasswordReplacement(
        string field,
        string value,
        string expectedMessage)
    {
        // Arrange
        UserUpdateRequest request = CreateValidRequest(field, value);

        // Act
        TestValidationResult<UserUpdateRequest> result = _validator.TestValidate(request);

        // Assert
        AssertFieldError(result, field, expectedMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UserUpdateRequestValidator_AllowsBlankPasswordToKeepCurrentOne(string? password)
    {
        // Arrange
        UserUpdateRequest request = CreateValidRequest(
            nameof(UserUpdateRequest.Password),
            password);

        // Act
        TestValidationResult<UserUpdateRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void UserUpdateRequestValidator_RejectsMissingStatus()
    {
        // Arrange
        UserUpdateRequest request = new(
            Username: "grace.hopper",
            Password: null,
            IsActive: null);

        // Act
        TestValidationResult<UserUpdateRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(request => request.IsActive)
            .WithErrorMessage("El estado de la cuenta es obligatorio.");
    }

    [Fact]
    public void UserUpdateRequestValidator_AcceptsStrongPasswordReplacement()
    {
        // Arrange
        UserUpdateRequest request = CreateValidRequest(
            nameof(UserUpdateRequest.Password),
            "NuevaSegura1!");

        // Act
        TestValidationResult<UserUpdateRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    private static UserUpdateRequest CreateValidRequest(string field, string? value)
    {
        UserUpdateRequest request = new(
            Username: "grace.hopper",
            Password: null,
            IsActive: true);

        return field switch
        {
            nameof(UserUpdateRequest.Username) => request with { Username = value! },
            nameof(UserUpdateRequest.Password) => request with { Password = value },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };
    }

    private static void AssertFieldError(
        TestValidationResult<UserUpdateRequest> result,
        string field,
        string expectedMessage)
    {
        switch (field)
        {
            case nameof(UserUpdateRequest.Username):
                result.ShouldHaveValidationErrorFor(request => request.Username)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(UserUpdateRequest.Password):
                result.ShouldHaveValidationErrorFor(request => request.Password)
                    .WithErrorMessage(expectedMessage);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }
}
