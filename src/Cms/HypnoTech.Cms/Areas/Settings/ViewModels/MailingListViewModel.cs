using System.Collections.Generic;
using HypnoTech.Common.Dal.MailingLists;

namespace HypnoTech.Cms.Areas.Settings.ViewModels;

public sealed record MailingListViewModel(
    string Search, long Count, IReadOnlyList<MailingListSubscriber> Rows, int Page, bool HasNext);
