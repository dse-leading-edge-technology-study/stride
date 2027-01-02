# Changelog

## 1.2.0

- Add the optional Meta Quest OpenXR sample with a 10 m pier, a tracked camera and Touch controls for starting, stopping and returning to the start.
- Support a USB-forwarded relay on Android with opt-in clock synchronization. Existing PC clients keep the original WebSocket protocol.
- Add sample scene reference checks and tests for mismatched device clocks and cached input.

## 1.1.0

- Checked Unity 6.7 LTS against the 6000.7.0f1 and 6000.7.1f1 managed assemblies.
- Use XR Core Utilities to select the configured origin base and HMD camera. Preserve manual head assignments.
- Accept position and rotation tracking flags when a provider does not report isTracked. An explicit loss still stops locomotion.
- Add tests for tracking, multi-camera rigs and separate locomotion roots.
- Use the Newtonsoft Json 3.2.2 package distributed with Unity 6.7.

## 1.0.0

- Initial Stride 1.1 WebSocket receiver with local filtering, timeout and automatic reconnect.
- Horizontal, collision-aware XR Origin locomotion with head, rig and custom headings.
- Editor setup menu, live inspectors, a 40 m calibration course and Play Mode tests.
