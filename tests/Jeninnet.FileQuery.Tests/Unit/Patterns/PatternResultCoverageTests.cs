//
// Copyright (c) Jeninnet.
// Part of the Jeninnet Platform.
// Platform Repository: https://github.com/TarekNajem04/Jeninnet.Platform/ [PENDING]
// Solution Repository: https://github.com/TarekNajem04/Jeninnet.FileQuery [LIVE]
// Licensed under the MIT License.
//
namespace Jeninnet.FileQuery.Tests.Unit.Patterns;

/// <summary>
/// Tests for <see cref="PatternResult{T}"/>, <see cref="PatternException"/>, and <see cref="PatternSyntaxException"/>.
/// </summary>
[TestClass]
public class PatternResultCoverageTests {
    /// <summary>
    /// Verifies that a successful result has the correct properties.
    /// </summary>
    [TestMethod]
    public void Should_HaveCorrectProperties_When_PatternResultSuccess() {
        var result = PatternResult<string>.Success("ok");
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("ok");
        result.Error.Should().BeNull();
    }

    /// <summary>
    /// Verifies that a failed result has the correct properties and throws when accessing the value.
    /// </summary>
    /// <exception cref="AssertionFailedException">Thrown when the test assertion fails.</exception>
    [TestMethod]
    public void Should_HaveCorrectProperties_When_PatternResultFailure() {
        const string error = "something went wrong";
        var result = PatternResult<string>.Fail(error);
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(error);

        try {
            _ = result.Value;
            throw new AssertionFailedException("Should have thrown InvalidOperationException");
        }
        catch(InvalidOperationException) { /* Ignore */ }
    }

    /// <summary>
    /// Verifies that the message and inner exception are preserved when throwing a PatternException.
    /// </summary>
    [TestMethod]
    public void Should_PreserveMessage_When_PatternExceptionThrown() {
        const string msg = "error msg";
        var ex = new PatternException(msg);
        ex.Message.Should().Be(msg);

        var inner = new InvalidOperationException("inner");
        var ex2 = new PatternException(msg, inner);
        ex2.Message.Should().Be(msg);
        ex2.InnerException.Should().Be(inner);
    }

    /// <summary>
    /// Verifies that the message and pattern are preserved when throwing a PatternSyntaxException.
    /// </summary>
    // Justification: the type is obsolete-but-shipped until the next major removal;
    // this test pins its behavior until then (CS0618 suppressed locally).
#pragma warning disable CS0618
    [TestMethod]
    public void Should_PreserveMessage_When_PatternSyntaxExceptionThrown() {
        const string msg = "syntax error";
        var ex = new PatternSyntaxException("*.txt", msg);
        ex.Message.Should().Be(msg);
        ex.Pattern.Should().Be("*.txt");
    }
#pragma warning restore CS0618
}
