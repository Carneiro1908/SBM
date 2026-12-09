// DTOs/Auth/LoginRequest.cs
// Data Transfer Object for login requests.

using FluentValidation;

namespace SBM.AuthApi.DTOs.Auth;

public class LoginRequest
{
    public string AccountName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

// Validator for LoginRequest using FluentValidation
public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.AccountName)
            .NotEmpty().WithMessage("Account name is required.")
            .MaximumLength(255)
            .Must(value => !string.IsNullOrWhiteSpace(value?.Trim()))
            .WithMessage("Account name is required.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(6).WithMessage("Password must be at least 6 characters.");
    }
}
