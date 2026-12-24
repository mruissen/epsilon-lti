using System.Diagnostics.CodeAnalysis;
using CsvHelper;
using Epsilon.Abstractions;

namespace Epsilon;

/// <summary>Generates the code that writes an <see cref="EdubadgeRecord"/> as CSV.</summary>
[CsvRecordMap(typeof(EdubadgeRecord))]
[SuppressMessage("Performance", "CA1812", Justification = "Only read by the source generator of CsvHelper.")]
internal sealed partial class EdubadgeRecordMap;
