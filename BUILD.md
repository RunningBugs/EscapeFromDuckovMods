# MOD 源码与回归测试

开发环境为 .NET SDK 10.0.100。请先确认仓库根目录的 `dlls` 链接指向本机《逃离鸭科夫》2.3.30 的 `Duckov_Data/Managed`。这个链接使用了原开发机的绝对路径，其他电脑需要按实际安装位置调整。

在仓库根目录用 Bash 构建单个 MOD 并运行独立测试。

```bash
export DOTNET_CLI_HOME="$PWD/obj/dotnet-home"
export NUGET_PACKAGES="$PWD/obj/nuget/"
dotnet build BossLiveMapMod/BossLiveMapMod.csproj -c Release
dotnet run -c Release -f net10.0 --project checks/save/SaveTests.csproj
dotnet run -c Release -f net10.0 --project checks/order/SortTests.csproj
```

Release 构建会更新所选 MOD 的 `ReleaseExample` 目录。如果游戏的 `Mods` 目录直接链接到这里，请先退出游戏。

两套独立测试不需要游戏 DLL。存档测试使用临时文件，背包测试覆盖 10,000 组随机数据。
