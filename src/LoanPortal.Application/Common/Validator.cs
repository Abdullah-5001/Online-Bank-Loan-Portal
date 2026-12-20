using System.Text.RegularExpressions;

namespace LoanPortal.Application.Common;

/// <summary>
/// Small fluent validator used by every use case before any business logic runs.
/// Collects all field errors and throws a single <see cref="ValidationException"/> (HTTP 400).
/// </summary>
public sealed partial class Validator
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.OrdinalIgnoreCase);

    public Validator Rule(bool isValid, string field, string message)
    {
        if (!isValid)
        {
            if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = new List<string>();
            list.Add(message);
        }
        return this;
    }

    public Validator Required(string? value, string field, string label, int maxLength = 200) =>
        Rule(!string.IsNullOrWhiteSpace(value), field, $"{label} is required.")
        .Rule(value is null || value.Trim().Length <= maxLength, field, $"{label} must be {maxLength} characters or fewer.");

    public Validator Optional(string? value, string field, string label, int maxLength) =>
        Rule(value is null || value.Trim().Length <= maxLength, field, $"{label} must be {maxLength} characters or fewer.");

    public Validator Email(string? value, string field = "email") =>
        Required(value, field, "Email", 254).Rule(value is null || EmailRegex().IsMatch(value.Trim()), field, "Enter a valid email address.");

    public Validator Cnic(string? value, string field = "nationalIdNumber") =>
        Required(value, field, "CNIC", 15).Rule(value is null || CnicRegex().IsMatch(value.Trim()), field, "CNIC must be in the format 12345-1234567-1.");

    public Validator Phone(string? value, string field = "phoneNumber") =>
        Required(value, field, "Phone number", 20).Rule(value is null || PhoneRegex().IsMatch(value.Replace(" ", "").Replace("-", "")), field, "Enter a valid Pakistani mobile number, e.g. +92 300 1234567.");

    public Validator Password(string? value, string field = "password") =>
        Required(value, field, "Password", 128)
        .Rule(value is null || System.Text.Encoding.UTF8.GetByteCount(value) <= 72, field, "Password must be at most 72 UTF-8 bytes.")
        .Rule(value is null || value.Length >= 8, field, "Password must be at least 8 characters.")
        .Rule(value is null || (value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit) && value.Any(c => !char.IsLetterOrDigit(c))),
            field, "Password must contain upper and lower case letters, a number and a symbol.");

    public Validator Positive(decimal value, string field, string label) => Rule(value > 0, field, $"{label} must be greater than zero.");
    public Validator NonNegative(decimal value, string field, string label) => Rule(value >= 0, field, $"{label} cannot be negative.");
    public Validator Range(int value, int min, int max, string field, string label) => Rule(value >= min && value <= max, field, $"{label} must be between {min} and {max}.");
    public Validator Range(decimal value, decimal min, decimal max, string field, string label) => Rule(value >= min && value <= max, field, $"{label} must be between {min} and {max}.");
    public Validator NotEmpty(Guid value, string field, string label) => Rule(value != Guid.Empty, field, $"{label} is required.");
    public Validator Defined<TEnum>(TEnum value, string field, string label) where TEnum : struct, Enum => Rule(Enum.IsDefined(value), field, $"Select a valid {label}.");

    public void ThrowIfInvalid()
    {
        if (_errors.Count > 0)
            throw new ValidationException(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$")] private static partial Regex EmailRegex();
    [GeneratedRegex(@"^\d{5}-\d{7}-\d$")] private static partial Regex CnicRegex();
    [GeneratedRegex(@"^(\+92|0092|0)3\d{9}$")] private static partial Regex PhoneRegex();
}
