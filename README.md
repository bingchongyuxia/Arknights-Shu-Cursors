<h1 align="center">明日方舟 · 黍的动态光标</h1>
<p align="center">Windows 原生 ANI 动画　·　每套 17 种状态　·　32 / 48 / 64 像素</p>
<p align="center">《明日方舟》非官方同人作品</p>

**[下载双主题整合包](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/releases/download/v1.1.1/Shu-Bundle.zip)**　·　[查看 v1.1.1 更新](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/releases/tag/v1.1.1)　·　[校验文件](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/releases/download/v1.1.1/SHA256SUMS.txt)

| 黍 · 稻穗摇摇 | 黍泡泡 · 午后小憩 |
| :---: | :---: |
| [![稻穗摇摇的 17 种指针动画](Shu-Harvest/Preview.gif)](Shu-Harvest/Preview.gif) | [![黍泡泡的 17 种指针动画](Shu-Paopao/Preview.gif)](Shu-Paopao/Preview.gif) |
| 黍守在箭头旁，金色稻穗轻轻摇动。 | 系统忙起来，黍泡泡就顶着小叶子打个盹。 |
| **[单独下载稻穗摇摇](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/releases/download/v1.1.1/Shu-Harvest.zip)** | **[单独下载黍泡泡](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/releases/download/v1.1.1/Shu-Paopao.zip)** |

## 选了 64 像素，指针还是很小

Windows 重新加载光标方案时，有时会把 48 和 64 像素的动画都缩到 32 像素。用尺寸选择器点击「应用光标」，程序会按你选的尺寸加载 17 种指针，并逐一核对尺寸和点击位置。窗口底部显示系统当前箭头的实测宽度。

**用了一会儿又变小了？** v1.1.1 新增「后台守护尺寸」。完整解压上面的任意一个安装包，打开 `ShuSize.exe`，勾选「后台守护尺寸」再点「应用光标」。已安装旧版的用户也可直接按此步骤升级。

## 安装与换尺寸

1. **完整解压 ZIP**，双击 `ShuSize.exe`。请把程序和旁边的主题文件夹放在一起。程序只为当前用户安装，无需管理员权限。
2. **选择主题和大小**。喜欢小巧的可选 32 像素，日常使用可以先试 48 像素，想看清动作细节可选 64 像素。左侧可切换常规、链接和忙碌动画，放大图下方是原尺寸预览。
3. **点击「应用光标」**，查看窗口底部的实测尺寸。以后换主题或尺寸也请通过这个按钮应用。两个独立包各包含一个主题的全部尺寸，整合包可以在两个主题间切换。

<p align="center"><img src="ShuSize.png" alt="黍的动态光标尺寸选择器，左侧为动态预览，右侧为主题、尺寸、登录恢复和后台守护选项" width="704"></p>

### 选择何时恢复尺寸

两项功能首次安装时都不勾选。修改选项后，请点击「应用光标」保存设置。

| 你的使用场景 | 如何设置 | 程序何时退出 |
| --- | --- | --- |
| 只想换一次大小 | 两项都不选 | 关掉安装窗口即可 |
| 每次登录后变小 | 只选「登录时恢复尺寸」 | 登录时复查，约 30 秒后退出 |
| 使用中偶尔又变小 | 选「后台守护尺寸」，会同时勾选登录恢复 | 关闭安装窗口后仍在托盘运行，下次登录自动启动 |

守护程序约每 2 秒检查一次指针尺寸和点击位置。发现不符时，它只修复当前方案中异常的指针。切到其他主题或改用混搭指针时，守护会暂停。切回这两套完整方案后自动继续。它不会修改显示缩放，也不接管游戏自己绘制的指针。

右键单击任务栏通知区域的黍图标，可以立即检查、仅本次退出，或选择「关闭守护和登录恢复」永久停用。若只想保留登录时短暂检查，可在安装器中取消「后台守护尺寸」，保留「登录时恢复尺寸」并重新应用。

### 还原设置

首次应用前，程序会备份原指针方案。点击「还原设置」并确认，可恢复首次使用前的指针并关闭本工具的登录恢复与后台守护。请保留原指针文件。还原后，已安装的方案仍可供切换。

## 离线试用与传统安装

打开主题目录下的 `Try.html` 可离线试用全部 17 种状态。网页试用不会更改系统指针。

如果只想用传统安装方式，进入主题目录下的 `32`、`48` 或 `64` 文件夹，右键单击 `Install.inf`，选择「安装」。按 `Win + R`，输入 `main.cpl`，在「指针」页选择相应方案并应用。传统安装可能需要管理员权限，实际显示尺寸由 Windows 决定。

## 源码与构建

程序使用 C#、Windows Forms 和 .NET Framework 4.x，运行时无需 Python。发布的程序未做代码签名，可核对发布页的 SHA-256 校验值，也可以自行编译。

下载完整仓库，在 Windows PowerShell 中进入仓库根目录，运行 `./build.ps1`。脚本使用本机 .NET Framework 的 C# 编译器，从两套主题各自的三个 ZIP 读取素材，在 `dist/v1.1.1` 输出三个安装包和校验文件。构建时会用 `ShuSize.exe --check` 检查文件，检查过程不会切换光标。重新构建时可通过 `-OutputDirectory` 指定空目录。

程序将光标与首次备份保存在 `%LOCALAPPDATA%\ShuCursors\v11`。可选登录项名为 `ShuCursors.AutoSize.v11`。两个主题共用一份备份和登录设置。

[反馈问题](https://github.com/bingchongyuxia/Arknights-Shu-Cursors/issues) 时请注明 Windows 版本、主题、所选尺寸、实测宽度，以及问题出现在应用后还是重新登录后。
