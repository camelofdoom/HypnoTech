using HypnoTech.Common.Dal.MailingLists;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Common.Dal.EntityFrameworkCore;

public static class MailingListModelExtensions
{
    public static ModelBuilder AddHypnoTechMailingLists(this ModelBuilder model)
    {
        var table = model.Entity<MailingListSubscriber>();
        table.ToTable("mailingListSubscribers");
        table.HasKey(row => row.Id);
        table.Property(row => row.Id).HasMaxLength(64).ValueGeneratedNever();
        table.Property(row => row.Scope).HasMaxLength(129).IsRequired();
        table.Property(row => row.Email).HasMaxLength(254).IsRequired();
        table.Property(row => row.ConsentText).IsRequired();
        table.Property(row => row.UnsubscribeToken).HasMaxLength(64).IsRequired();
        table.HasIndex(row => new { row.Scope, row.Email }).IsUnique();
        return model;
    }
}
