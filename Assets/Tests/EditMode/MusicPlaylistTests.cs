using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class MusicPlaylistTests
    {
        [Test]
        public void PlaylistTracksAreStreamed()
        {
            // The game's own piano is the music; recorded tracks are optional and
            // join only once their licence allows a commercial release.
            var playlist = Resources.Load<MusicPlaylist>("MusicPlaylist");
            Assert.IsNotNull(playlist);
            Assert.IsNotNull(playlist.tracks);
            foreach (AudioClip track in playlist.tracks)
            {
                Assert.IsNotNull(track);
                Assert.AreEqual(AudioClipLoadType.Streaming, track.loadType, track.name);
            }
        }
    }
}
