using AetheriaPark.Business.Features.Users;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Users;

public sealed class UserCreateRequestValidatorTests
{
    private readonly UserCreateRequestValidator _validator = new();

    public static IEnumerable<object[]> InvalidValues()
    {
        yield return
        [
            nameof(UserCreateRequest.Username),
            "   ",
            "El nombre de usuario es obligatorio.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Username),
            new string('a', 51),
            "El nombre de usuario no debe superar 50 caracteres.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "",
            "La contraseña es obligatoria.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "Ab1!",
            "La contraseña debe tener al menos 8 caracteres.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            $"Aa1!{new string('a', 125)}",
            "La contraseña no debe superar 128 caracteres.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "abcdefg1!",
            "La contraseña debe incluir al menos una letra mayúscula.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "ABCDEFG1!",
            "La contraseña debe incluir al menos una letra minúscula.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "Abcdefgh!",
            "La contraseña debe incluir al menos un número.",
        ];
        yield return
        [
            nameof(UserCreateRequest.Password),
            "Abcdefg1",
            "La contraseña debe incluir al menos un carácter especial.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void UserCreateRequestValidator_RejectsBlankOverlongAndWeakCredentials_WithSpanishMessages(
        string field,
        string value,
        string expectedMessage)
    {
        // Arrange
        UserCreateRequest request = CreateValidRequest(field, value);

        // Act
        TestValidationResult<UserCreateRequest> result = _validator.TestValidate(request);

        // Assert
        AssertFieldError(result, field, expectedMessage);
    }

    [Fact]
    public void UserCreateRequestValidator_RejectsMissingStatus()
    {
        // Arrange
        UserCreateRequest request = new(
            EmployeeId: Guid.CreateVersion7(),
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: null);

        // Act
        TestValidationResult<UserCreateRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(request => request.IsActive)
            .WithErrorMessage("El estado de la cuenta es obligatorio.");
    }

    [Fact]
    public void UserCreateRequestValidator_AcceptsStrongCredentials()
    {
        // Arrange
        UserCreateRequest request = CreateValidRequest(
            nameof(UserCreateRequest.Password),
            "Segura1!");

        // Act
        TestValidationResult<UserCreateRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    private static UserCreateRequest CreateValidRequest(string field, string value)
    {
        UserCreateRequest request = new(
            EmployeeId: Guid.CreateVersion7(),
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: true);

        return field switch
        {
            nameof(UserCreateRequest.Username) => request with { Username = value },
            nameof(UserCreateRequest.Password) => request with { Password = value },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };
    }

    private static void AssertFieldError(
        TestValidationResult<UserCreateRequest> result,
        string field,
        string expectedMessage)
    {
        switch (field)
        {
            case nameof(UserCreateRequest.Username):
                result.ShouldHaveValidationErrorFor(request => request.Username)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(UserCreateRequest.Password):
                result.ShouldHaveValidationErrorFor(request => request.Password)
                    .WithErrorMessage(expectedMessage);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }
}
