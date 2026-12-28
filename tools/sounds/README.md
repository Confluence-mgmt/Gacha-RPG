# Hear the sounds of the menus

Open `sounds.html` in a browser, on a phone if you can. It is one file with everything in it and needs no net. It is not part of the app.

It holds what `client/Assets/Game/Sound/Logic/CueSounds.cs` makes. After a change there, write it anew (or `SoundPageTests` is red):

```
SOUND_PAGE=write dotnet test client/Dotnet/Tests --filter FullyQualifiedName~SoundPageTests
```

`template.html` is the page without the sounds.
