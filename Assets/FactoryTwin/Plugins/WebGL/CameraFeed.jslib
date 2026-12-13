// Hands camera events to the page around the Unity canvas, and to the page framing it, if there is one.
mergeInto(LibraryManager.library, {
  CameraFeedSend: function (namePointer, jsonPointer) {
    var name = UTF8ToString(namePointer);
    var detail = JSON.parse(UTF8ToString(jsonPointer));
    window.dispatchEvent(new CustomEvent(name, { detail: detail }));
    if (window.parent && window.parent !== window) window.parent.postMessage({ type: name, detail: detail }, '*');
  }
});
