namespace IsshinAsshina.Core.Domain;

public sealed record InvoiceDeliveryResult(string InvoiceNumber, byte[] InvoicePdf);
