using AetheriaPark.Business.Features.Users;
using FluentValidation.TestHelper;

namespace AetheriaPark.UnitTests.Features.Users;

public sealed class UserStatusRequestValidatorTests
{
    private readonly UserStatusRequestValidator _validator = new();

    [Fact]
    public void UserStatusRequestValidator_RejectsMissingStatus()
    {
        // Arrange
        UserStatusRequest request = new(IsActive: null);

        // Act
        TestValidationResult<UserStatusRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldHaveValidationErrorFor(request => request.IsActive)
            .WithErrorMessage("El estado de la cuenta es obligatorio.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UserStatusRequestValidator_AcceptsExplicitStatus(bool isActive)
    {
        // Arrange
        UserStatusRequest request = new(isActive);

        // Act
        TestValidationResult<UserStatusRequest> result = _validator.TestValidate(request);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
