using AetheriaPark.Business.Features.Employees;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Employees;

public sealed class EmployeeRequestValidatorTests
{
    private readonly EmployeeRequestValidator _validator = new();

    public static IEnumerable<object[]> InvalidValues()
    {
        yield return
        [
            nameof(EmployeeRequest.FirstName),
            "   ",
            "El nombre es obligatorio.",
        ];
        yield return
        [
            nameof(EmployeeRequest.FirstName),
            new string('a', 101),
            "El nombre es demasiado largo.",
        ];
        yield return
        [
            nameof(EmployeeRequest.LastName),
            "   ",
            "El apellido es obligatorio.",
        ];
        yield return
        [
            nameof(EmployeeRequest.LastName),
            new string('a', 101),
            "El apellido es demasiado largo.",
        ];
        yield return
        [
            nameof(EmployeeRequest.DocumentNumber),
            "   ",
            "El número de documento es obligatorio.",
        ];
        yield return
        [
            nameof(EmployeeRequest.DocumentNumber),
            new string('a', 31),
            "El número de documento es demasiado largo.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "   ",
            "El correo electrónico es obligatorio.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            $"{new string('a', 250)}@example.com",
            "El correo electrónico es demasiado largo.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "correo-invalido",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "  @  ",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "a@ ",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "a@@example.com",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "a@b",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "a@example.com.",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Email),
            "user@[192.168.1.1]",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Phone),
            new string('1', 31),
            "El teléfono es demasiado largo.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Role),
            "Supervisor",
            "El rol debe ser Admin o RideOperator.",
        ];
        yield return
        [
            nameof(EmployeeRequest.Role),
            "   ",
            "El rol debe ser Admin o RideOperator.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void EmployeeRequestValidator_RejectsBlankOverlongMalformedAndUnknownValues(
        string field,
        string value,
        string expectedMessage)
    {
        // Arrange
        EmployeeRequest request = CreateRequest(field, value);

        // Act
        TestValidationResult<EmployeeRequest> result = _validator.TestValidate(request);

        // Assert
        AssertFieldError(result, field, expectedMessage);
    }

    private static EmployeeRequest CreateRequest(string field, string value)
    {
        EmployeeRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "DOC-001",
            Email: "ada@example.com",
            Phone: null,
            Role: "RideOperator");

        return field switch
        {
            nameof(EmployeeRequest.FirstName) => request with { FirstName = value },
            nameof(EmployeeRequest.LastName) => request with { LastName = value },
            nameof(EmployeeRequest.DocumentNumber) => request with { DocumentNumber = value },
            nameof(EmployeeRequest.Email) => request with { Email = value },
            nameof(EmployeeRequest.Phone) => request with { Phone = value },
            nameof(EmployeeRequest.Role) => request with { Role = value },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };
    }

    private static void AssertFieldError(
        TestValidationResult<EmployeeRequest> result,
        string field,
        string expectedMessage)
    {
        switch (field)
        {
            case nameof(EmployeeRequest.FirstName):
                result.ShouldHaveValidationErrorFor(request => request.FirstName)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(EmployeeRequest.LastName):
                result.ShouldHaveValidationErrorFor(request => request.LastName)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(EmployeeRequest.DocumentNumber):
                result.ShouldHaveValidationErrorFor(request => request.DocumentNumber)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(EmployeeRequest.Email):
                result.ShouldHaveValidationErrorFor(request => request.Email)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(EmployeeRequest.Phone):
                result.ShouldHaveValidationErrorFor(request => request.Phone)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(EmployeeRequest.Role):
                result.ShouldHaveValidationErrorFor(request => request.Role)
                    .WithErrorMessage(expectedMessage);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }
}
