using AetheriaPark.Business.Features.Buyers;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Buyers;

public sealed class BuyerRequestValidatorTests
{
    private readonly BuyerRequestValidator _validator = new();

    public static IEnumerable<object[]> InvalidValues()
    {
        yield return
        [
            nameof(BuyerRequest.FirstName),
            "   ",
            "El nombre es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.FirstName),
            new string('a', 101),
            "El nombre es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.LastName),
            "   ",
            "El apellido es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.LastName),
            new string('a', 101),
            "El apellido es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.DocumentNumber),
            "   ",
            "El número de documento es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.DocumentNumber),
            new string('a', 31),
            "El número de documento es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            $"{new string('a', 250)}@example.com",
            "El correo electrónico es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "correo-invalido",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "a@b",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "ada@example.com.",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "ada@[127.0.0.1]",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Phone),
            new string('1', 31),
            "El teléfono es demasiado largo.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void BuyerRequestValidator_RejectsBlankOverlongAndMalformedFields(
        string field,
        string value,
        string expectedMessage)
    {
        // Arrange
        BuyerRequest request = CreateRequest(field, value);

        // Act
        TestValidationResult<BuyerRequest> result = _validator.TestValidate(request);

        // Assert
        AssertFieldError(result, field, expectedMessage);
    }

    private static BuyerRequest CreateRequest(string field, string value)
    {
        BuyerRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "DOC-001",
            Email: null,
            Phone: null);

        return field switch
        {
            nameof(BuyerRequest.FirstName) => request with { FirstName = value },
            nameof(BuyerRequest.LastName) => request with { LastName = value },
            nameof(BuyerRequest.DocumentNumber) => request with { DocumentNumber = value },
            nameof(BuyerRequest.Email) => request with { Email = value },
            nameof(BuyerRequest.Phone) => request with { Phone = value },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };
    }

    private static void AssertFieldError(
        TestValidationResult<BuyerRequest> result,
        string field,
        string expectedMessage)
    {
        switch (field)
        {
            case nameof(BuyerRequest.FirstName):
                result.ShouldHaveValidationErrorFor(request => request.FirstName)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(BuyerRequest.LastName):
                result.ShouldHaveValidationErrorFor(request => request.LastName)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(BuyerRequest.DocumentNumber):
                result.ShouldHaveValidationErrorFor(request => request.DocumentNumber)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(BuyerRequest.Email):
                result.ShouldHaveValidationErrorFor(request => request.Email)
                    .WithErrorMessage(expectedMessage);
                break;
            case nameof(BuyerRequest.Phone):
                result.ShouldHaveValidationErrorFor(request => request.Phone)
                    .WithErrorMessage(expectedMessage);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }
}
