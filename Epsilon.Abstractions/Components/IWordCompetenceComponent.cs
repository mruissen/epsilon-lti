using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Epsilon.Abstractions.Components;

public interface IWordCompetenceComponent
{
    Task<Body?> AddToWordDocument(MainDocumentPart mainDocumentPart);
}