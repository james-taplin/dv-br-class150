# Class 150 for Derail Valley

A two-car British Rail Class 150 diesel multiple unit, as a drivable passenger train for Derail Valley.

![The Class 150](images/front.jpg)

- An engine and a working right-hand cab in each car
- Sliding passenger doors, cab doors, and gangways you can walk through between cars and between coupled units
- Lit saloons, working wipers, and dry interiors in the rain
- Runs passenger services through Passenger Jobs
- Couples and works in multiple; the two cars can also be parted
- Optional seated passengers with DV People
- Optional turbo exhaust smoke with TurboTurbo

## Install

1. Install these first:
   - [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)
   - [Custom Car Loader](https://www.nexusmods.com/derailvalley/mods/324) 3.1.12 or newer
   - [Passenger Jobs](https://www.nexusmods.com/derailvalley/mods/203)
   - [DV Language Helper](https://www.nexusmods.com/derailvalley/mods/823)
2. Download the ZIP from [Releases](https://github.com/james-taplin/dv-br-class150/releases/latest).
3. Close the game. Open Unity Mod Manager, choose Derail Valley, and drop the ZIP on the **Mods** tab.
4. Start the game.

By hand: copy the `dvrt_class150` folder from the ZIP into `Derail Valley\Mods`. When updating, delete the old folder first.

**Getting one:** spawn it with the comms radio, which always places the complete pair, or take a job from Passenger Jobs: regional jobs use 2 or 4 cars, intercity jobs 6 or 8, where the platforms are long enough. It does not appear at stations by itself. In career you need the DH4 licence, and Multiple Unit to drive both engines from one cab.

**Seated passengers:** install [DV People](https://www.nexusmods.com/derailvalley/mods/1601), then copy the 16 files from the mod's `passengers` folder into `Derail Valley\Mods\DV_People\PassengerCars`. Copy them again when you update the mod.

**Exhaust smoke:** with [TurboTurbo](https://www.nexusmods.com/derailvalley/mods/1700) installed, both cars use the smoke settings that come with the mod. There is nothing to copy.

## Driving

![The driving position](images/cab.jpg)

1. In each car, switch on the breaker and starter fuses and hold the engine start button until it runs.
2. Join the MU cable and air hoses between the cars if you parted them.
3. Release both handbrakes. In the leading cab, set the reverser and release the brakes.
4. Open the throttle. The transmission changes up by itself, later with more throttle.

One engine alone gives half the power. Stop before moving the reverser.

| ![Side](images/side.jpg) | ![Saloon at night](images/saloon.jpg) |
|---|---|
| ![Doors open](images/doors.jpg) | ![Seats](images/seats.jpg) |

## Building from source

You need Unity 2019.4.40f1, Git Bash, Python with UnityPy and numpy, and your own copy of the game with the mods above.

1. Import `CarCreator.unitypackage` from [Custom Car Loader](https://github.com/derail-valley-modding/custom-car-loader/releases) into `UnityProject`. This version was built with 3.1.9.
2. Run `tools/class150.sh build build/first`, then `check` and `package` on the same folder. The top of the script lists every step and setting.

| Folder | Contents |
|---|---|
| `UnityProject` | Unity project that assembles, checks and exports both cars |
| `model` | Scripts that prepare the model in Blender and draw the textures |
| `runtime` | Small helper DLL: spawns the complete pair and keeps cab readouts and sounds right |
| `passengers` | Seats and doorways for DV People |
| `package`, `licence` | The player readme and TurboTurbo smoke settings, and the licences of others' work |
| `checks`, `tools` | Automatic checks and the build script |

The finished models are included, so Blender is only needed to change them, and Pillow and OpenCV only to redraw the textures. To change the model, get the original from [timblewee's page](https://sketchfab.com/3d-models/train-class-150-dmu-transport-for-wales-c8247601e3b84d40a7227548ca41829f) and see the top of `model/prepare.py`.

## Licence

The train is adapted from **[Train - Class 150 DMU Transport for Wales](https://sketchfab.com/3d-models/train-class-150-dmu-transport-for-wales-c8247601e3b84d40a7227548ca41829f)** by **[timblewee](https://sketchfab.com/timblewee)**, under [CC BY 4.0](licence/CC-BY-4.0.txt). Keep that credit if you share it or anything made from it.

Everything the project added is public domain, under the [Unlicense](LICENSE). [CREDITS.md](CREDITS.md) says which is which.

No Derail Valley files are included. This is a fan-made mod, not connected with the makers of the game or any train operator.
