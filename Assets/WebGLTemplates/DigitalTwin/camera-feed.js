// Shows a camera's stream when the Unity app raises ON_CameraFeed_CLICK, and puts it away on
// ON_CameraFeed_CLOSE.
(function () {
  var panel = document.getElementById('feed');
  var screen = document.getElementById('feed-screen');

  function content(cameraId, url) {
    var video = /\.(mp4|webm|ogg|m3u8)($|\?)/i.test(url);
    var player = document.createElement(video ? 'video' : 'iframe');
    player.src = url;
    if (video) player.autoplay = player.muted = player.loop = player.playsInline = true;
    else player.title = 'Stream of ' + cameraId;
    return player;
  }

  function open(feed) {
    // A camera with no stream shows nothing, so the CCTV view stays clear.
    var url = (window.CAMERA_STREAMS || {})[feed.cameraId];
    if (!url) {
      close();
      return;
    }
    document.getElementById('feed-camera').textContent = feed.cameraId;
    document.getElementById('feed-zone').textContent = feed.zoneName;
    document.getElementById('feed-sample').hidden = url.indexOf('streams/') !== 0;
    screen.replaceChildren(content(feed.cameraId, url));
    panel.hidden = false;
  }

  function close() {
    panel.hidden = true;
    // Removing the player also stops it downloading.
    screen.replaceChildren();
  }

  window.addEventListener('ON_CameraFeed_CLICK', function (event) { open(event.detail); });
  window.addEventListener('ON_CameraFeed_CLOSE', close);
  document.getElementById('feed-close').addEventListener('click', close);
})();
