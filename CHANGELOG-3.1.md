# AuraSync 3.1.0 — Artwork and Flow

- Preserve source album artwork up to 4096 pixels on its longest side; decode outside the UI thread and retry delayed or small thumbnails without replacing better artwork with smaller versions.
- Background choices: Solid Black, Music Cover, Centered Album + Lyrics, Music Cover Only, Centered Album Only.
- Centered layouts preserve aspect ratio inside a square frame, avoid enlargement beyond source pixels, show track and artist and fill the remaining screen with an album-derived gradient.
- Cover-only modes work independently of synchronized lyrics; the existing lyrics master switch still controls the presentation. Backdrop is click-through and behind open applications. The existing transparency setting still applies.
- Liquid Motion / Inner Flow uses elapsed-time decorative motion, cached cubic ribbon paths and smooth line transitions; Focus Flow eases the previous line upward while the current line enters. Existing FPS controls and lyric timing remain.
- Existing settings, interface, edge lighting, updater and installer identity remain unchanged except for new backdrop choices and version.

## Windows visual acceptance tests

1. Install over 3.0; check existing presets and settings, app version, and access to settings during playback.
2. Play tracks with high-res, low-res, non-square, delayed and missing artwork; check sharpness, no falsely upscaled centered image, title/artist and album color changes. The media session controls the available resolution.
3. Try all five background modes, both 0% and 100% transparency, while apps remain above the backdrop. Selecting a background at 100% initially sets transparency to 0%; users can change it.
4. Cover-only: test a track with no synced lyrics, switch between cover-only and lyrics while playing, pause/resume and disable lyrics. No lyrics should appear in either only mode.
5. Liquid Motion and Focus Flow: check transitions, rapid consecutive lines, multilingual text, seek forward/back, pause/resume, animation speed changes, disabled animations, 30/60/120/144 Hz where supported. Compare CPU/GPU usage and dropped frames to 3.0.
6. Test monitor DPI and screen switching. Verify upgrade/uninstall and in-app update discovery after publication.

Windows CI verifies compilation and packaging. Visual quality, real media sessions and measured FPS require Windows playback testing before publishing.
