# MyCummins 故障码字段模型分析记录

本文记录 `mycummins-fault-code-model` 变更的数据源盘点、字段映射证据、原生观察和未解决项。所有结论只来自本机安装目录或反编译/反射观察结果；没有使用公开协议默认值或猜测公式补全字段。

## 1. 数据源盘点

| 数据源 | 路径 | 格式/读取方式 | 只读可访问性 | 结论 |
| --- | --- | --- | --- | --- |
| 中文说明 | `Intelect/INSITE/FaultsInfo_ZH.xml` | UTF-8 XML（带 BOM），`<XML_RESOURCE><RESOURCE><STRING ID="...">` | 只读文件，可完整解析 | 20,560 条 `STRING`，ID 1001–22254；无重复 ID |
| 英文说明 | `Intelect/INSITE_DataPack/INSITE_DataPack_XmlResources/FaultsInfo_EN.xml` | 同上 | 只读文件，可完整解析 | 20,560 条，ID 集合与中文完全一致 |
| ECM 代码列表 | `Intelect/INSITE/ECMCodeList.dat` | 整文件 XOR `0x25` 后为 XML | 只读文件，可解码 | `PRODUCT ID="BDR"` 下 71 个 `ECMCODE`（`EF10004.09`–`EF10077.04`）；无故障码/DTC/SPN/FMI/PID |
| 元数据库 | `Intelect/INSITE_DataPack/Metadata.db` | 加密 SQLite，页面 4096 字节对齐（2,392,064 字节 = 584 页）；文件头含 16 字节随机前缀及固定 `10 00 01 01 0c 40 20 20`，其余页面为密文 | 通过安装目录自带的 `Cummins.INSITE.Kernel.MetadataServices.dll` 的 `DatabaseReader`（Devart ODBC Driver for SQLite）只读访问 | 包含完整故障码映射表 `FaultInfoGroup_<group>` 与 `FaultsInfoGroup` |
| FnP 数据库 | `Intelect/INSITE_DataPack/FnPDatabase.db` | 同为加密 SQLite 风格（8,904,704 字节 = 2174 页） | 用同一 `DatabaseReader` 返回 `DatabaseConnectionFail`，未打开 | 未取到故障码字段映射 |
| EP&EPS 数据库 | `Intelect/INSITE_DataPack/EP&EPS.db` | 同为加密 SQLite 风格（61,440 字节 = 15 页） | 同上，`DatabaseConnectionFail` | 未取到故障码字段映射 |
| ECM 镜像分析数据库 | `Intelect/INSITE_DataPack/ECMImageAnalyzerData.db` | 同为加密 SQLite 风格（110,592 字节 = 27 页） | 同上，`DatabaseConnectionFail` | 未取到故障码字段映射 |
| 模拟器文件 | `Intelect/INSITE_DataPack/Simulators/*`（84 个文件：79 个 XML + 5 个 `.nms` 二进制） | XML 全部可被 `lxml` 解析，根元素 `Simulator`，元素集合 `Action/Actions/DoWrite/Feature/Monitors/Parameter/Parameters/Preconditions/StartOn/StopOn/Trigger` | 只读文件 | 79 个 XML 中无 `SPN`/`FMI`/`DTC`/`fault` 关键字，也无故障数据读取参数 ID（`16786053` 等）；5 个 `.nms` 为二进制，无可读故障表 |
| 故障原生模块 | `Intelect/INSITE/` 下 `Cummins.INSITE.CNL.FaultDataProvider.dll`、`FaultsDataOM.dll`、`FaultsInformationAddIn.dll`、`MuxFaultData.dll`、`PCLWrapper.dll` | 详见第 3 节 | 只读文件 | 提供字段布局、状态/引擎小时读取规则及接口字段名 |

> 说明：`Metadata.db` 的加密文件直接交给 SQLite 或 Devart ODBC（无 INSITE 读取器）会报 `unsupported file format` / `file is not a database`。本次通过安装目录内的 `Cummins.INSITE.Kernel.MetadataServices.dll`（x64 .NET Framework 程序集）反射调用其 `DatabaseReader` 读取，查询语句取自同程序集 `MetadataDatabaseQueries` 的实际字段：
> - `SELECT * FROM FaultsInfoGroup`
> - `SELECT * FROM FaultInfoGroup_{0} WHERE FaultCode = {1}`

### 1.1 `FaultsInfo_ZH.xml` 解析（任务 1.2）

- `STRING` 条目：20,560 条；非数字 ID：0 条；重复 ID：0 条；空文本：0 条。
- ID 范围：1001–22254。
- 重复规则验证：用合成临时 XML（`1001` 出现两次：`first`、`second`）调用同一解析函数，结果保留后一条 `second` 并记录被覆盖编号 `[1001]`，见 `work/verify_model.py` 的 `check_duplicate_rule`。
- **关键发现**：`FaultsInfo_ZH.xml` 的 `ID` 是**说明资源 ID（ResourceID）**，不是故障码。故障码由 `Metadata.db` 的 `FaultInfoGroup_<group>.FaultCode` 给出，通过同一行的 `ResourceID` 指向 `STRING[@ID='<ResourceID>']`。例如 `FaultCode=1` 对应 `ResourceID=1001`，说明为“排气压力传感器电路 #1 - 电压高于正常值，或对高压电源短路”。

### 1.2 `FaultsInfo_EN.xml` 对照（任务 1.3）

- 条目数：20,560，与中文一致。
- 编号集合差异：中文有而英文无 = 0；英文有而中文无 = 0（`zh-en`、`en-zh` 均为空集）。
- 文本完全相同：3,519 条（其余为英文译文，未自动用于中文说明）。
- 两个文件均无重复 ID。

## 2. 故障码字段关联分析（任务 2.1）

### 2.1 来源表结构（`Metadata.db`）

`FaultsInfoGroup`：`ModuleType` → `GroupID`。共 955 个 `ModuleType`，映射到 24 个组：

`0, 4, 5, 6, 12, 14, 15, 18, 19, 20, 39, 47, 59, 61, 69, 71, 75, 76, 81, 90, 103, 130, 135, 137`

`FaultInfoGroup_<group>` 每张表列：

`FaultCode, ResourceID, SourceIdentifier, ParameterIdentifier, FailureModeIndicator, FailureModeIndicator2, SuspectParameterName, Lamp`

字段对应关系：

| 模型字段 | 数据库列 | ODX 表达 | 说明 |
| --- | --- | --- | --- |
| 故障码 / DTC 数值 | `FaultCode` | `DTC/TROUBLE-CODE`、`DISPLAY-TROUBLE-CODE` | INSITE 界面“Fault Code”列使用的编号；已确认是故障码，不是 XML 里的资源 ID |
| 中文说明 | `ResourceID` → `FaultsInfo_ZH.xml` 的 `STRING[@ID]` | `DTC/TEXT` | 例如 `FaultCode=1` → `ResourceID=1001` |
| SPN | `SuspectParameterName` | `DTC/SDGS/SDG/SD[@TI='SPN']` | `-1` 视为缺失 |
| FMI | `FailureModeIndicator` | `DTC/SDGS/SDG/SD[@TI='FMI']` | `-1` 视为缺失；Grid 布局中列名对应 `FMI` 属性 |
| FMI2 | `FailureModeIndicator2` | `DTC/SDGS/SDG/SD[@TI='FMI2']` | `-1` 视为缺失；Grid 布局中列名对应 `FMI2` 属性 |
| PID | `ParameterIdentifier` | `DTC/SDGS/SDG/SD[@TI='PID']` | `-1` 视为缺失 |
| SID | `SourceIdentifier` | `DTC/SDGS/SDG/SD[@TI='SID']` | `-1` 视为缺失 |
| Lamp | `Lamp` | `DTC/SDGS/SDG/SD[@TI='LAMP']` | 空串或 `-1` 视为缺失；保留数据库原值（如 `Y`、`R`、`None`、`On`、`Flash`、`White`） |

### 2.2 统计结果

- 24 个 `FaultInfoGroup_<group>` 表合计 **19,079 行**，覆盖 **14,065 个不同 `FaultCode`**（0–22491）。
- 12,065 个故障码只出现在 1 个组；2,000 个故障码出现在多个组。多组间 SPN/FMI/FMI2/PID/SID 存在 754 个冲突故障码（连 Lamp 一起算 765 个），所以模型**保留组维度**，不做跨组覆盖或合并。
- 所有 19,079 行的 `ResourceID` 都能在 `FaultsInfo_ZH.xml` 找到说明（缺失说明 = 0）。XML 中有 2,607 条说明未被任何故障映射行引用。
- 字段存在/缺失（按 19,079 行统计）：

| 字段 | 有值行数 | 缺失行数（`-1`/空） |
| --- | ---: | ---: |
| SPN | 15,564 | 3,515 |
| FMI | 17,291 | 1,788 |
| FMI2 | 15,887 | 3,192 |
| PID | 2,015 | 17,064 |
| SID | 2,346 | 16,733 |
| LAMP | 19,076 | 3 |

- 全部字段都齐全的行只有 2 行；因此未解决清单共 19,077 行（见 `MyCummins/fault_code_unresolved.tsv`）。

### 2.3 其他数据源检查结论

- `ECMCodeList.dat`：XOR `0x25` 后是 `<PRODUCTS><PRODUCT ID="BDR">` 的 `<ECMCODE CODE="..."/>` 列表（71 条，`EF10004.09` 等），属于 ECM 代码/product 列表，没有故障号到 DTC/SPN/FMI/PID 的映射。
- Simulators XML：79 个 XML 的 330 个参数 ID 中没有故障读取参数（`16786053/16786047/16786048/16786049/199008/199009/199010`），没有 `SPN/FMI/DTC/fault` 文本；5 个 `.nms` 为二进制模拟器文件，没有可读故障映射。
- `FnPDatabase.db`、`EP&EPS.db`、`ECMImageAnalyzerData.db`：用 `MetadataServices` 的 `DatabaseReader` 均返回 `DatabaseConnectionFail`；没有从中取到任何字段值。

### 2.4 组与模块类型的证据

每个组对应的模块类型列表写入模型文件 `GROUPS/GROUP/@MODULE-TYPES`，来源为 `Metadata.db:FaultsInfoGroup`；例如 `GroupID=0` 对应模块类型 `21 23 33 93 94 98 99 100 104 107 114 124 131 490 491`，`GroupID=135` 对应 904 个模块类型，`GroupID=4` 对应 `1 2 3 4`。

## 3. 原生 DLL 观察（任务 2.2）

反编译使用本机 `ilspycmd 11.2.0.10050`；反编译输出保存在
`openspec/changes/mycummins-fault-code-model/work/decompiled/`。

| 模块 | 文件位置/大小 | 观察位置 | 观察结果 |
| --- | --- | --- | --- |
| `Cummins.INSITE.CNL.FaultDataProvider.dll` | `Intelect/INSITE/Cummins.INSITE.CNL.FaultDataProvider.dll`，295,216 字节，C++/CLI 混合程序集 | `GtisReader.ReadFaultCodeData`（`GtisReader.cs:47-126`）；`PreGtisReader.ReadFaultCodeData`（`PreGtisReader.cs:30-132`） | 故障身份/状态/计数通过数据服务参数读取：GTIS 读取参数数组 `16786053`，每项结构字段 `16786048`=故障码、`16786047`=故障类型、`16786049`=计数；PreGTIS 读取数组 `1`，字段 `199008`=故障码、`199009`=故障类型、`199010`=计数 |
| 同上 | 同上 | `FaultPackageProvider.SetCSSFaultCountData`（`FaultPackageProvider.cs:1072-1110`）；`ECMFaultType.cs:3-7`；`FaultPackageProvider.CreateFaultPackageWithoutFCA`（`FaultPackageProvider.cs:1203-1255`） | 状态规则：`FaultType == ECMFaultType.Active(1)` → `Status="A"`，否则 `Status="I"`；`ECMFaultType` 枚举为 `Inactive=0, Active=1`；无 FCA 时 Active 故障码进入 `UFD.UPA`，其余进入 `UFD.UPI` |
| 同上 | 同上 | `GtisReader.ReadEngineHours`（`GtisReader.cs:225-260`）；`PreGtisReader.ReadFaultSnapShot`（`PreGtisReader.cs:241-300`） | 冻结帧仅观察到“按故障码读引擎小时”：GTIS 调用 `ExecuteOperation(26)`，参数 `16786048`，读取字段 `16777244`；PreGTIS 读取数组 `2`，按字段 `199008` 查故障码并读参数 `9`（`/1000` 得到小时） |
| 同上 | 同上 | `FaultPackageWorker.GetFCAData`（`FaultPackageWorker.cs:415-..., 589-...`）；故障上传 JSON 模板字符串（文件偏移 `0x280a0`） | FCA 原生分析返回 `FD`/`FD_ABR`；上传模板含 `FaultCode, OccurrenceTime, Status, Count, SPN, FMI, LampColor, LampDevice, PCodes, LanguageKey`。这些是 FCA 字段格式，不是本机故障码到 SPN/FMI 的静态映射 |
| `FaultsDataOM.dll` | `Intelect/INSITE/FaultsDataOM.dll`，368,944 字节，原生 COM/类型库 | ASCII 类型库属性名字符串：`0x52894` `Code`、`0x528a3` `Status`、`0x528b6` `Count`、`0x528cc` `LastOccurrence`、`0x528e7` `Lamp`、`0x528f8` `PID`、`0x52908` `SID`、`0x52918` `J1587FMI`、`0x5292c` `J1939FMI`、`0x52940` `SPN`、`0x5294f` `Description`、`0x52968` `IsActive`；快照接口 `IFaultSnapshot`/`FaultSnapshot` 属性 `0x52a3c` `MILStatus`、`0x52a53` `OBDFaultStatus`、`0x52a70` `EngineRunTime`、`0x52a8b` `FaultType`、`0x52aa4` `FaultCompletionStatus`、`0x52ac6` `SuccessfulDriveCycles`、`0x52aeb` `SuccessfulWarmupCycles`、`0x52b0f` `RawLastOccurrence` | 仅提供 COM 对象字段名，无数据读取规则或字节布局 |
| `FaultsInformationAddIn.dll` | `Intelect/INSITE/FaultsInformationAddIn.dll`，3,218,224 字节，原生 | 符号字符串（如 `0x2127f0` `CFaultsDataReader::readFaultCodes`、`0x230ea8` `CFaultsInfoWorkerImpl::ReadFaults`） | UI/插件层读取故障并展示；未得到独立字段映射规则 |
| `MuxFaultData.dll` | `Intelect/INSITE/MuxFaultData.dll`，692,016 字节，原生 | 符号 `0x718a0` `CMuxFaultDataReader::readFaultCodesArray` | 多路复用故障读取符号；未取得伪代码 |
| `PCLWrapper.dll` | `Intelect/INSITE/PCLWrapper.dll`，27,932,464 字节，原生，无导出函数 | 标识符字符串：`0x1694874` `pfc.UUDSDTCUtil.GetFailureMode`、`0x1694893` `pfc.UUDSDTCUtil.GetSuspectParameterNumber`、`0x16948bd` `pfc.UUDSDTCUtil.GetFaultStatus`、`0x16ed657` `GetFaultCode`、`0x16ec16d` `parseSnapshotData`、`0x16ec197` `parseSnapshotDataForGTIS5`、`0x16948dc` `pfc.UUDSDTCUtil.GetUDSDTCStatus`、`0x16948fc` `GetDTCSeverity`；另见 `0x16927xx` 的 `pT.parseSnapshotData` 系列 | 未找到这些字符串的代码交叉引用，也没有导出符号；**未能取得 J1939/J1708/UDS 报文逐字节身份、状态、冻结帧布局的伪代码** |

`Grid_FaultCodes.xml`（`Intelect/INSITE/Layouts`/`XMLResources`）中的列绑定了 `FaultCode` 行的 `PID`、`SID`、`FMI`、`FMI2`、`SPN` 属性；`FaultsInfo.xsl` 的输出属性为 `PID`、`SID`、`J1587FMI`、`J1939FMI`、`SPN`。这两个界面定义与 `FaultsDataOM` 字段名一致，但本次未观察到能证明 `FailureModeIndicator`/`FailureModeIndicator2` 与 J1587/J1939 的一一对应关系，因此模型保留原始列名 `FMI`/`FMI2`，不擅自重命名。

## 4. 未解决清单（任务 2.3）

完整逐故障码清单：`MyCummins/fault_code_unresolved.tsv`（19,077 行；列为 `group`、`fault_code`、`resource_id`、`missing_fields`、`checked_sources`）。模型定义 `MyCummins/fault_code_model.xml` 中未确认的字段不写入 `FIELD`，只保留已确认字段；`verify_model.py` 已验证模型、ODX 字段集合与数据库导出一致。

仍缺项/未解决规则：

1. **SPN**：3,515 行无值（`-1`）。
2. **FMI**：1,788 行无值（`-1`）。
3. **FMI2**：3,192 行无值（`-1`）。
4. **PID**：17,064 行无值（`-1`）。
5. **SID**：16,733 行无值（`-1`）。
6. **Lamp**：3 行为空。
7. **J1939/J1708/UDS 报文字节级身份/状态/冻结帧布局**：仅看到函数名和参数 ID 观察结果，未取得 `GetFailureMode`、`GetSuspectParameterNumber`、`GetFaultStatus`、`parseSnapshotData`、`parseSnapshotDataForGTIS5` 的伪代码。冻结帧除“故障码→引擎小时”外没有确认的完整参数列表/布局。
8. **其他 DataPack 数据库**（`FnPDatabase.db`、`EP&EPS.db`、`ECMImageAnalyzerData.db`）：本次读取器返回连接失败，没有取到值。
9. **独立的 DTC 数值编码**：模型只使用已观察到的 `FaultCode` 作为 ODX `TROUBLE-CODE`；没有把公开 J1939/UDS 的 SPN/FMI/DTC 编码公式当作证据。`FaultCode` 的数值是否等价于某个协议的原始 DTC 编码未在本机数据源中得到进一步区分。

已检查的来源：`Metadata.db`（`FaultInfoGroup_*`/`FaultsInfoGroup`）、`FaultsInfo_ZH.xml`、`FaultsInfo_EN.xml`、`ECMCodeList.dat`、`INSITE_DataPack/Simulators/*`、上述原生 DLL。**没有使用公开协议默认值或猜测公式补全任何字段。**

## 5. ODX DTC 模型与生成器消费（任务 3.1–3.3）

### 5.1 模型文件

`MyCummins/fault_code_model.xml`（非 JSON）：

- `SOURCES`：数据源路径、条目数、重复 ID 数及中英文 ID 集合一致性。
- `GROUPS`：24 个组的 `MODULE-TYPES` 与来源表。
- `READING-RULES`：状态/身份/冻结帧的观察结果与未解决说明，附来源位置。
- `FAULTS`：19,079 个 `(group, FaultCode)` 记录：
  - 属性：`GROUP`、`CODE`、`RESOURCE-ID`、`SOURCE`；
  - `TEXT LANG="ZH"`：中文说明及 `faults-zh:STRING[@ID='...']` 来源；
  - `FIELD`：只写数据库中有值的字段（`SPN`/`FMI`/`FMI2`/`PID`/`SID`/`LAMP`），每个字段带 `SOURCE`（精确到 `Metadata.db:FaultInfoGroup_<group>[FaultCode=<code>].<column>`）。

### 5.2 生成器消费结果

`MyCummins/odx_build.py` 已改为直接读取 `fault_code_model.xml`（不再直接读取 `FaultsInfo_ZH.xml`）：

- 为每个组生成一个 `DTC-DOP`（`id-mm-dtcdop-g<group>`），其 `DESC` 与 `SDGS` 说明组和模块类型；
- 每个 `(group, FaultCode)` 生成一个 `DTC`，`TROUBLE-CODE`/`DISPLAY-TROUBLE-CODE` 使用 `FaultCode`，`TEXT` 使用中文说明；
- 已确认字段通过 DTC 下的 `SDGS/SDG/SD` 表达（`TI` 为字段名，`SI` 为来源），缺失字段不生成 SD。

执行结果：

```text
Built 4 ODX-D files (19079 DTCs across 24 module groups) and MyCummins.pdx; validated against odx_220.xsd.
```

验证脚本 `openspec/changes/mycummins-fault-code-model/work/verify_model.py` 输出：

```text
model: groups=24 rows=19079 unique=19079 field_values=72179 missing_zh_text=0
odx: dtc_count=19079 matches model fields and descriptions
duplicate_rule: kept last text and recorded overridden id 1001
json: no .json files under MyCummins
```

### 5.3 粒度说明

同一 `FaultCode` 在不同 `ModuleType` 组可能有不同的说明和 SPN/FMI/PID/SID；ODX 共享层按组生成 24 个 `DTC-DOP`，不把冲突值合并成一个。后续 ECU/诊断层变更可以选择对应组引用；未确认字段保持不存在，不用默认值填充。

## 6. 复现命令

```bash
# 重新生成模型（需先有 work/dbexport 导出与 XML 文件）
cd openspec/changes/mycummins-fault-code-model/work
python build_model.py

# 生成 ODX 并用 odx_220.xsd 校验
cd D:/odx/MyCummins
python odx_build.py

# 校验模型/ODX 字段证据、重复规则和无 JSON
cd D:/odx/openspec/changes/mycummins-fault-code-model/work
python verify_model.py
```

`Metadata.db` 导出工具源码在当前变更 `work/dbtool/`（`Query.cs`/`Export.cs`），通过引用安装目录的 `Cummins.INSITE.Kernel.MetadataServices.dll` 只读查询；未修改 `Intelect/` 下任何文件。
