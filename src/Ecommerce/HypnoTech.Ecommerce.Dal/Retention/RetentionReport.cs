namespace HypnoTech.Ecommerce.Dal.Retention;

public sealed class RetentionReport
{
    public bool Preview { get; internal init; }
    public int CancelledOrdersDeleted { get; internal set; }
    public int OrdersRedacted { get; internal set; }
    public int SalesDeleted { get; internal set; }
    public int RecipientsCleared { get; internal set; }
    public int Held { get; internal set; }
    public int UnknownDate { get; internal set; }
    public int NeedsReview { get; internal set; }
    public int NotDue { get; internal set; }
    public int Changed { get; internal set; }
    public int Errors { get; internal set; }
}
