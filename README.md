# Stardew Physically Based Rendering

An experimental pixel lighting mod for Stardew Valley. The first milestone is a full-farm lighting preview with a movable lantern, surface maps, soft shadows and light reflected onto the ground.

The material estimator uses the local game's sprite silhouettes and colours. It estimates the shape of raised objects and the surface response of individual pixels. The results are artistic approximations. Sprite art alone cannot determine physical dimensions or reflectance.

## Development

The project targets Stardew Valley 1.6.15 and SMAPI 4.5.2 on Windows, macOS and Linux. Use the .NET 8 SDK with .NET 6 reference packs. Build against your own SMAPI game directory. The build never deploys into the game.

    dotnet run --project tests -c Release
    dotnet build src -c Release -p:GamePath="/path/to/Stardew Valley"

## License

MIT © BallRoller Games. This repository contains original code only. No game files, save data or farm captures are distributed.
