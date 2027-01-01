using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using HypnoTech.Common.Discovery;
using HypnoTech.Media.Dal.Repositories;
using HypnoTech.Media.Models;

namespace HypnoTech.Media.Frontend;

/// <summary>Only register mappings for media with public, standalone detail routes.</summary>
public sealed class MediaSitemapProvider(
    IPhotoAlbumRepository albums, IVideoRepository videos,
    Func<PhotoAlbum, SitemapPage> gallery = null, Func<YouTubeVideo, SitemapPage> video = null) : ISitemapProvider
{
    public async IAsyncEnumerable<SitemapPage> GetPagesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (gallery != null)
        {
            foreach (var album in await albums.GetPhotoAlbumsAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (album.Photos is { Count: > 0 } && gallery(album) is { } page)
                {
                    yield return page;
                }
            }
        }

        if (video != null)
        {
            foreach (var item in await videos.GetVideosAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!string.IsNullOrWhiteSpace(item.YouTubeId) && video(item) is { } page)
                {
                    yield return page;
                }
            }
        }
    }
}
