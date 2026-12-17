# Cloudwake

Standalone Unity 6.6 project (6000.6.8f1) using URP 17.6. The wake uses a compute shader and was tested on Windows with Direct3D 11. Open the project folder in Unity Hub, open `Assets/Cloudwake/Cloudwake.unity`, and enter Play mode.

**[Watch Ray Marching a Sea of Clouds in Unity on YouTube](https://youtu.be/B2moBace4M4)**

Made by [Arian Khatiban](https://x.com/ArianKhatiban) · [GameDevBox](https://www.youtube.com/channel/UCgXs2PTiL19Rv1qOn1SI7XQ)

[Wishlist Recursive Nightmare on Steam](https://store.steampowered.com/app/4987450/Recursive_Nightmare/?utm_source=github&utm_medium=readme&utm_campaign=cloudwake)

| Input | Effect |
| --- | --- |
| WASD or arrow keys | Steer the rowboat and take over from automatic rowing |
| Space | Toggle automatic rowing |
| Left mouse drag | Sweep clouds aside directly |

The boat starts rowing automatically. Its hull parts the cloud cover and the oars leave separate curved sweeps. The cloud banks build up along the trail and drift back into it.

Select **Cloud Sea.mat** to change optical density, height, size, wind, palette, or raymarch steps. Lower the density threshold for more cloud cover. Select **Cloudwake Controller** in the scene to change speed, refill time, or the hull and oar displacement radii.
