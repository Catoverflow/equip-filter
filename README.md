# Equip to filter / 一键过滤

A mod for Probably Stolen. Right click and equip a filter, then click a container to filter. Optimized for large containers. Supports Kotton Fabric, Water Filters, Hydroreed Filters and filters from other mods.

一键过滤：右键装备滤芯点击容器即可进行过滤，对大容量容器进行了额外优化。支持韧棉织物、滤芯、芦苇滤芯、mod滤芯。

## How it works

- Works with every item that has the game's `WATER_FILTER` tag: kotton fabric, hydroreed filters, water filters, and other mods' filters. A filter that can already be equipped keeps its own use: the UV lamp has the tag too and is left out this way. Wine bottles are not filtered.
- Same result as pouring the liquid through a water pitcher with that filter: what is caught, the durability it costs, the limit of 10000 steps per liquid. The steps are counted at once and the durability is written once, so a large filter on a large container does not lag.
- Dragging a filter works as before, so containers with filter slots still take it.
- The game's `WaterHelper.HandleFilter` is not called, so what other mods add to it does not apply here.

## Install

Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3861456944), or copy the `EquipFilter` folder into the game's `Mods` folder. Then activate the mod in the game's mod list and restart.

## Build

Needs Mono's C# compiler (`csc` or `mcs`) and the game installed.

```sh
./build.sh            # builds into dist/EquipFilter
./build.sh install    # also copies it into the game's Mods folder
```

Set `GAME_DIR` if the game is not in the default Steam library. Built for game versions 1.0.1.5 and 1.0.2.2 (beta).

## License

MIT
