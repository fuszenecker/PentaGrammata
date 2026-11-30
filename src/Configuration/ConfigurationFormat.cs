using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Promptuarium;
using Promptuarium.Serializer;

namespace PentaGrammata.Configuration;

/// <summary>
/// The settings and window-size files are <c>PRMT:CFG1-LE</c> containers, written and read by
/// <see cref="PromptuariumSerializer"/> (the layout is specified in Promptuarium's <c>SERIALIZER_FORMAT.md</c>).
/// </summary>
public static class ConfigurationFormat
{
    /// <summary>
    /// The major version assumed for a per-user settings file without
    /// <see cref="AppConfiguration.AppMajorVersion"/>: every such file was written by 2.x.
    /// </summary>
    public const int LegacyMajorVersion = 2;

    /// <summary>The major version of this build (from <c>version.txt</c>, stamped into the assembly).</summary>
    public static int CurrentMajorVersion { get; } = typeof(ConfigurationFormat).Assembly.GetName().Version?.Major ?? LegacyMajorVersion;

    /// <summary>
    /// The signature of every file the application writes, spelled out rather than taken from the package: the files
    /// stay version 1 of the layout, which every reader since 2.0 understands.
    /// </summary>
    public const string Signature = "PRMT:CFG1-LE";

    /// <summary>
    /// The options of every file the application reads and writes: the configuration signature. The serializer (8.4+)
    /// signs a tree by its content (<c>PRMT:CFG2-LE</c> as soon as one value has a type of version 2), so every
    /// persisted property must keep a form of version 1: <c>double</c>, <c>string</c>, <c>bool</c>, enums (by name),
    /// <c>byte[]</c>, objects, dictionaries and lists of them, and integers declared
    /// <c>[PromptuariumType(PromptuariumType.Float64)]</c>. Reading accepts both versions.
    /// </summary>
    public static PromptuariumSerializerOptions Options { get; } = new()
    {
        Signature = Signature,
    };

    /// <summary>
    /// The major version a settings file was written by: its <c>AppMajorVersion</c>, or
    /// <see cref="LegacyMajorVersion"/> for files from before the field.
    /// </summary>
    public static int ReadMajorVersion(byte[] bytes)
    {
        var root = PromptuariumSerializer.Deserialize<Dictionary<string, object?>>(bytes, Options);
        return root.TryGetValue(nameof(AppConfiguration.AppMajorVersion), out var value) && value is IConvertible major and not string
            ? Convert.ToInt32(major, System.Globalization.CultureInfo.InvariantCulture)
            : LegacyMajorVersion;
    }

    /// <summary>
    /// Checks a settings file with <see cref="PromptuariumSerializer.Validate"/> before it is read: a damaged file is
    /// refused with its structural errors and the paths of their nodes. Warnings are allowed, like the reader allows them.
    /// </summary>
    /// <exception cref="InvalidDataException">The bytes are not a Promptuarium tree, or the tree has errors.</exception>
    public static void EnsureValid(byte[] bytes)
    {
        IReadOnlyList<ValidationProblem> problems;
        try
        {
            problems = PromptuariumSerializer.Validate(Element.FromBytes(bytes, Options.LoadOptions), Options);
        }
        catch (PromptuariumException ex)
        {
            throw new InvalidDataException($"Not a Promptuarium file: {ex.Message}", ex);
        }

        var errors = problems.Where(problem => problem.IsError).ToArray();
        if (errors.Length > 0)
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
        }
    }
}
