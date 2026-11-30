# NCG Main Hub Asset

`NCG_MainHub.jpg` is the current main hub/background art supplied by the user.

- Source copy: `Assets/NCG/Art/Backgrounds/NCG_MainHub.jpg`
- Runtime copy: `Assets/Resources/NCG_MainHub.jpg`
- Loaded by `NCGGreybox.ApplyHubBackground()` at startup
- Buttons remain Unity UI controls layered over the artwork
- The artwork itself is decorative and does not intercept clicks (`raycastTarget = false`)

Future replacement art should keep the same filename or update the resource path in the script.
