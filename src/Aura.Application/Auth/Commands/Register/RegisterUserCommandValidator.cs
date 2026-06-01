using FluentValidation;

namespace Aura.Application.Auth.Commands.Register;

public class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).WithMessage("Email must not exceed 256 characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.")
            .Must(IsUaicEmail)
            .WithMessage("Only institutional emails from the uaic.ro domain are allowed.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.");
    }

    // Match the host part exactly, so look-alike domains like "x@evil-uaic.ro" are rejected
    // while real student addresses on subdomains like "x@student.uaic.ro" are accepted.
    private static bool IsUaicEmail(string email)
    {
        var at = email.LastIndexOf('@');
        if (at < 0) return false;
        var host = email[(at + 1)..];
        return host.Equals("uaic.ro", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".uaic.ro", StringComparison.OrdinalIgnoreCase);
    }
}