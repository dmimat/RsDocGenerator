using System;

namespace JetBrains.Annotations
{
    /// <summary>
    /// Marks a <c>value</c> with <see cref="Flags.Member"/>.
    /// <para>Use <paramref name="value"/> and <see langword="null"/>.</para>
    /// </summary>
    /// <remarks>
    /// <para>First paragraph.</para>
    /// <para>Second paragraph with <see cref="System.IDisposable"/>,
    /// <see cref="UnknownType"/>, <see cref="string.Format(string, object)"/>,
    /// and <see href="https://example.com">a link</see>.</para>
    /// <list type="number"><item><description>First item.</description></item></list>
    /// <list type="bullet"><item><term>Name</term><description>Description.</description></item></list>
    /// <list type="table">
    /// <listheader><term>Key</term><description>Value</description></listheader>
    /// <item><term>A</term><description>B</description></item>
    /// </list>
    /// </remarks>
    /// <example><code>
    /// if (value &lt; 10)
    /// {
    ///   Console.WriteLine("%unchanged%");
    /// }
    /// </code></example>
    /// <seealso cref="T:JetBrains.Annotations.ExtendedSampleAttribute"/>
    public sealed class SampleAttribute : Attribute
    {
        /// <param name="value">The value to mark.</param>
        public SampleAttribute(string value) { }

        /// <summary>The first member.</summary>
        public string Name { get; set; }
    }

    /// <summary>Another annotation with an overlapping name.</summary>
    public sealed class ExtendedSampleAttribute : Attribute
    {
        /// <summary>The second member.</summary>
        public string OtherName { get; set; }
    }

    /// <summary>Helper flags.</summary>
    public enum Flags
    {
        /// <summary>The flag value.</summary>
        Member
    }

    public sealed class UndocumentedAttribute : Attribute { }
}

namespace Unrelated
{
    /// <summary>This type is outside the annotation namespace.</summary>
    public class Outside { }
}
