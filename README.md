# MyCummins

MyCummins 使用 ODX 2.2.0（ODX-D XML / PDX）作为唯一诊断数据格式，不再生成或读取 `fault-code-*.json` 等 JSON 数据文件。

## 目录

```
MyCummins/
  odx_build.py               生成、校验 ODX 并打包 PDX
  index.html                 直接读取 ODX XML 的页面
  ecu_diag_layer.xml         ECU 清单、协议层和拆分规则（无 JSON）
  ecu_layer_analysis.md      ECU / 诊断层证据记录
  fault_code_model.xml       故障码字段模型（来源：Metadata.db / FaultsInfo_ZH.xml，带证据）
  fault_code_analysis.md     故障码字段模型分析记录
  fault_code_unresolved.tsv  逐故障码未解决字段清单
  odx/
    MyCummins.pdx            PDX 交付包（含根目录 index.xml 目录清单）
    shared/MyCummins_SD.odx-d  共享层：每个故障组一份 DTC-DOP / DTC
    protocols/MyCummins_PR.odx-d  协议层（J1939、UDS、CLIPFORCVN、CPP）
    protocols/MyCummins_CPS.odx-d 空的通信参数壳，不填未证实的参数
    ecus/ECU_*.odx-d         每个有证据的 ECU 一个 ODX-D，只引用共享层
```

ECU 清单和层归属来自 `ecu_diag_layer.xml`。协议未确认的 ECU 不引用协议层。页面上的 J1939 / J1708 / UDS 按钮仍指向已经删除的 `ECU_J1939.odx-d`、`ECU_J1708.odx-d`、`ECU_UDS.odx-d`，那三个名字不是 ECU。故障码字段来源与未解决项见 `fault_code_analysis.md`。

## 生成与校验

在 `D:\odx\MyCummins` 执行：

```bash
python odx_build.py
```

该命令会：

1. 只读 `MyCummins/fault_code_model.xml`，按故障组生成共享层 `DTC-DOP`/`DTC`（每组一份，不复制到 ECU 文件）；
2. 只读 `MyCummins/ecu_diag_layer.xml`，生成协议层，以及每个 ECU 一个 `odx/ecus/ECU_<短名>.odx-d`；
3. 用本机 Softing DTS 8.16 的 `odx_220.xsd` 校验全部 ODX 文件，并检查跨文件 ID、`ID-REF`、`DOCREF`；
4. 校验通过后才写出 `odx/MyCummins.pdx`；校验失败时退出非零且不写 PDX。

只校验现有文件：

```bash
python odx_build.py validate
```

可用环境变量 `ODX_SCHEMA` 指定其他 `odx_220.xsd` 路径。

## DTS Monaco / Softing 验证

DTS 8.16 自带的命令行工程生成器可对 PDX 做导入与数据库检查：

```bash
"C:\Program Files (x86)\Softing\Diagnostic Tool Set 8\8.16\bin\DtsProjGen.exe" \
  ODXPDX MyCumminsCheck "D:\odx\MyCummins\odx\MyCummins.pdx" \
  /targetPath "<输出目录>" /v
```

也可在 DTS Venice / System Configurator 中新建工程：选择 `ODX/PDX file(s)`，把 `odx\MyCummins.pdx` 加入列表，勾选 `Run database check`，生成后在 DTS Monaco 中打开工程验证。

## 调用 INSITE 的 DLL 和库

浏览器页面不能加载 DLL。双击桌面上的「打开 MyCummins」（`D:\odx\MyCummins\打开MyCummins.vbs`）会启动 `bridge\InsiteBridge.exe` 并打开页面。页面里点「从 DLL 读取」。这个程序从安装目录加载 `Cummins.INSITE.Kernel.MetadataServices.dll`（不复制、不改安装目录），打开 `Metadata.db`。

重新编译：

```bash
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Data.dll /out:bridge\InsiteBridge.exe bridge\InsiteBridge.cs bridge\BridgeCalls.cs
```

同一进程里先打开 `Metadata.db` 之后，`FnPDatabase.db` 也能查。`EP&EPS.db` 和 `ECMImageAnalyzerData.db` 不走 `MetadataServices`，分别用 `Cummins.Insite.ECMImageAnalyzer.dll` 里的常量和 `DatabaseReader` 打开。四个插件 DLL 在这个进程里 `LoadLibrary` 后调用 `DllGetClassObject` / `CreateInstance`。`ConManWorker` 和 `CertificationCodes` 内部的 `CoCreateInstance` 改由已加载的 DLL 自己创建。`PasswordMultiLevelGTIS45` 和 `ConManWorker` 的 `CreateInstance` 返回 0 后保留引用，最后一次 `Release` 会读到空接口并结束进程。

## 本地页面验证

ODX 文件需要用本地 HTTP 打开，不能直接 `file://` 访问：

```bash
python -m http.server 8765 --directory "D:\odx\MyCummins"
```

浏览器打开 `http://127.0.0.1:8765/index.html`，点击“打印”。页面只会请求：

- `odx/shared/MyCummins_SD.odx-d`
- `odx/ecus/ECU_<ECU 短名>.odx-d`

不会请求任何 `.json` 文件；ODX 加载失败时页面显示错误，不回退 JSON。

当前身份/状态/冻结帧提取规则尚未由分析变更填入 ODX，因此真实测试帧会显示空故障结果；页面 DOP 解释器已支持读取 ODX `STRUCTURE` 中的 `VALUE` 参数和 `DTC-DOP` 说明。

verified 2026-12-29
