// The stream for each camera, by camera id. A video file or an HLS address the browser can play goes in as
// it is; anything else (an embeddable player page) is shown in a frame. Cameras left out open no panel.
//
// The entries below are sample clips rendered from the model, not real footage. Replace an entry with the
// camera's own address:
//
//   'CNC-A': 'https://example.com/cnc-a.m3u8',
window.CAMERA_STREAMS = {
  'CNC-A': 'streams/CNC-A.mp4',
  'CNC-B': 'streams/CNC-B.mp4',
  'ASM-A': 'streams/ASM-A.mp4',
  'ASM-B': 'streams/ASM-B.mp4',
  'QC-A': 'streams/QC-A.mp4',
  'PCK-A': 'streams/PCK-A.mp4',
  'PCK-B': 'streams/PCK-B.mp4',
  'WH-A': 'streams/WH-A.mp4',
  'WH-B': 'streams/WH-B.mp4',
  'DSP-A': 'streams/DSP-A.mp4',
  'DSP-B': 'streams/DSP-B.mp4',
  'DSP-C': 'streams/DSP-C.mp4',
  'UTL-A': 'streams/UTL-A.mp4',
  'OFF-A': 'streams/OFF-A.mp4',
  'OFF-B': 'streams/OFF-B.mp4',
};
