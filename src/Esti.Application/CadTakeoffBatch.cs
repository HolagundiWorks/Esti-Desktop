namespace Esti.Application;

public sealed record CadTakeoffRow(string Mark, string Floor, string Work, string Type, string Unit,
    decimal Quantity, string Source, string GeometryHash, string Parent, string Inputs, string Basis);

public sealed record CadTakeoffBatch(Guid DrawingId, string ContentHash, IReadOnlyList<CadTakeoffRow> Rows);
