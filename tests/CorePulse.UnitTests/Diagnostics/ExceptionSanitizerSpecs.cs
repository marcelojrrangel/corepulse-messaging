using CorePulse.Diagnostics;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Diagnostics;

public sealed class ExceptionSanitizerSpecs
{
    [Fact]
    public void ToSafeReason_returns_type_name_only()
    {
        var ex = new InvalidOperationException("sensitive user data: SSN 123-45-6789");
        ExceptionSanitizer.ToSafeReason(ex).Should().Be("InvalidOperationException");
    }

    [Fact]
    public void ToSafeLastError_returns_type_and_hash()
    {
        var ex = new InvalidOperationException("connection refused");
        var result = ExceptionSanitizer.ToSafeLastError(ex);
        result.Should().StartWith("InvalidOperationException:");
        result.Should().MatchRegex(@"^InvalidOperationException:[0-9A-Fa-f]{8}$");
    }

    [Fact]
    public void ToSafeLastError_same_message_same_hash()
    {
        var ex1 = new InvalidOperationException("boom");
        var ex2 = new InvalidOperationException("boom");
        ExceptionSanitizer.ToSafeLastError(ex1).Should().Be(ExceptionSanitizer.ToSafeLastError(ex2));
    }

    [Fact]
    public void ToSafeLastError_different_message_different_hash()
    {
        var ex1 = new InvalidOperationException("boom");
        var ex2 = new InvalidOperationException("bang");
        ExceptionSanitizer.ToSafeLastError(ex1).Should().NotBe(ExceptionSanitizer.ToSafeLastError(ex2));
    }

    [Fact]
    public void ToSafeReason_null_message_still_returns_type()
    {
        var ex = new InvalidOperationException(null!);
        ExceptionSanitizer.ToSafeReason(ex).Should().Be("InvalidOperationException");
    }

    [Fact]
    public void ToSafeLastError_null_message_produces_hash()
    {
        var ex = new InvalidOperationException(null!);
        var result = ExceptionSanitizer.ToSafeLastError(ex);
        result.Should().StartWith("InvalidOperationException:");
    }
}
