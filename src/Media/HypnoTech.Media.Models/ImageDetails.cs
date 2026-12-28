using System.Collections.Generic;
using System.Linq;

namespace HypnoTech.Media.Models;

// Describe a particular use of an image without changing the stored file or gallery schema.
public sealed record ImageDetails(string Path, string Alt = null, string Caption = null,
    int? Width = null, int? Height = null)
{
    public ImageDetails ForSharing(IEnumerable<ImageDetails> choices, string selectedPath, string socialAlt)
    {
        var selected = choices.FirstOrDefault(image => image.Path == selectedPath) ?? this;
        return string.IsNullOrWhiteSpace(socialAlt) ? selected : selected with { Alt = socialAlt.Trim() };
    }
}
