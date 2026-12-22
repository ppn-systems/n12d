// Copyright (c) 2026 PPN Corporation. All rights reserved.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics.CodeAnalysis;

namespace Nalix.Dashboard.Domain.Connection;

/// <summary>
/// The 256-bit observability access key, entered as 64 hexadecimal characters.
/// </summary>
/// <remarks>A value of this type is always well formed. <see cref="ToString"/> never reveals the key.</remarks>
public sealed class AccessKey : IEquatable<AccessKey>
{
    /// <summary>The length of the hexadecimal form.</summary>
    public const int HexLength = 64;

    private AccessKey(string hex) => Hex = hex;

    /// <summary>Gets the hexadecimal form, as typed but trimmed.</summary>
    public string Hex { get; }

    /// <summary>
    /// Parses user input.
    /// </summary>
    /// <param name="text">The input; surrounding white space is ignored.</param>
    /// <param name="key">The key when well formed.</param>
    /// <returns><see langword="true"/> when <paramref name="text"/> is 64 hexadecimal characters.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out AccessKey? key)
    {
        string trimmed = text?.Trim() ?? string.Empty;
        key = trimmed.Length == HexLength && trimmed.All(char.IsAsciiHexDigit) ? new AccessKey(trimmed) : null;
        return key is not null;
    }

    /// <summary>Gets the raw key bytes.</summary>
    /// <returns>A new 32-byte array.</returns>
    public byte[] ToBytes() => Convert.FromHexString(Hex);

    /// <inheritdoc/>
    public bool Equals(AccessKey? other) => other is not null && string.Equals(Hex, other.Hex, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as AccessKey);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Hex);

    /// <inheritdoc/>
    public override string ToString() => "AccessKey(hidden)";
}
