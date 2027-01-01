namespace HypnoTech.Ecommerce.Models
{
    public class DownloadCode
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public System.DateTime? AssignedAtUtc { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        public string AssignmentGroup { get; set; }

        public string Code { get; set; }

        // Pre-1.4 allocators only recognise a non-empty recipient as issued.
        public const string RemovedRecipient = "[removed]";

        public string AssignedTo { get; set; }

        public bool Assigned => AssignedAtUtc.HasValue || !string.IsNullOrEmpty(AssignedTo);
    }
}
