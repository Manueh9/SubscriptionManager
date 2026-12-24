// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;
using SubscriptionManager.API.Calendar;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="IcsFormatting"/> (spec 11.3, Fase 5 mini-fase A).</summary>
public class IcsFormattingTests
{
    [Fact]
    public void Escape_LeavesPlainTextUnchanged() =>
        Assert.Equal("Netflix", IcsFormatting.Escape("Netflix"));

    [Fact]
    public void Escape_EscapesBackslash() =>
        Assert.Equal("a" + new string('\\', 2) + "b", IcsFormatting.Escape("a" + '\\' + "b"));

    [Fact]
    public void Escape_EscapesSemicolon() =>
        Assert.Equal("a\\;b", IcsFormatting.Escape("a;b"));

    [Fact]
    public void Escape_EscapesComma() =>
        Assert.Equal("a\\,b", IcsFormatting.Escape("a,b"));

    [Fact]
    public void Escape_EscapesNewline() =>
        Assert.Equal("a\\nb", IcsFormatting.Escape("a\nb"));

    [Fact]
    public void Escape_CollapsesCrLfIntoASingleEscapedN() =>
        Assert.Equal("a\\nb", IcsFormatting.Escape("a\r\nb"));

    [Fact]
    public void Escape_EscapesBackslashFirst_SoItNeverCreatesANewEscapeSequence()
    {
        // Literal: a, \, ;, b — a backslash immediately followed by a semicolon. Escaping ';'
        // before '\' would turn that into "a\\;b" read as if the backslash already escaped the
        // semicolon; escaping '\' first keeps them as two independent escapes.
        var input = "a" + '\\' + ";b";
        var expected = "a" + new string('\\', 3) + ";b";

        Assert.Equal(expected, IcsFormatting.Escape(input));
    }

    [Fact]
    public void FoldLine_ReturnsShortLinesUnchanged() =>
        Assert.Equal("SUMMARY:Netflix", IcsFormatting.FoldLine("SUMMARY:Netflix"));

    [Fact]
    public void FoldLine_ReturnsALineOfExactly75OctetsUnchanged()
    {
        var line = new string('x', 75);

        Assert.Equal(75, Encoding.UTF8.GetByteCount(line));
        Assert.Equal(line, IcsFormatting.FoldLine(line));
    }

    [Fact]
    public void FoldLine_FoldsALongAsciiLine_WithCrLfAndASingleLeadingSpace()
    {
        var line = new string('x', 100);

        var folded = IcsFormatting.FoldLine(line);

        Assert.Contains("\r\n ", folded);

        var segments = folded.Split("\r\n ");
        Assert.All(segments, segment => Assert.True(Encoding.UTF8.GetByteCount(segment) <= 75));

        // Stripping the fold markers back out reconstructs the exact original line.
        Assert.Equal(line, string.Concat(segments));
    }

    [Fact]
    public void FoldLine_NeverSplitsAMultiByteUtf8CharacterInHalf()
    {
        // 74 ASCII bytes, then a 2-byte "é" sitting right across the 75-octet boundary —
        // a naive byte-count split would land in the middle of its second byte.
        var line = new string('x', 74) + "é" + new string('y', 10);

        var folded = IcsFormatting.FoldLine(line);
        var segments = folded.Split("\r\n ");

        Assert.All(segments, segment => Assert.True(Encoding.UTF8.GetByteCount(segment) <= 75));
        Assert.Equal(line, string.Concat(segments));
    }
}
