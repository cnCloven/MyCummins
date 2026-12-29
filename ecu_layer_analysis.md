# ECU 诊断层分析记录

本记录只采用安装目录里能指回去的证据。没有证据的 ECU、协议和故障归属不创建。
机器可读定义是 `MyCummins/ecu_diag_layer.xml`（不是 JSON）。生成器 `MyCummins/odx_build.py` 按该文件拆 ODX。

## 1. 线索与读取方式

| 线索 | 路径 | 实际内容 | 结论 |
| --- | --- | --- | --- |
| Simulators | `Intelect/INSITE_DataPack/Simulators/` | 84 个文件：79 个 GUID XML + 5 个 `.nms` 二进制 | XML 每个只有一个 `Feature/@Name`，GUID 对得上功能 DLL 的 CLSID，不是 ECU 名 |
| ECMImages | `Intelect/INSITE/ECMImages/` 四个 XML | `LegacyTokensMap.xml` 把 ECMType 数字映射到 token；`TemplateTypeConversion.xml` 把旧 ECMType 映射到 ModuleType。注释写明部分对应是旧版模板的假定 | 用来核对模块号，不据此新造 ECU 名 |
| ECMDataExtraction | `Intelect/INSITE/Cummins.INSITE.ECMDataExtraction.dll` | 清单里的 CLSID `{B6EDE2CE-4D76-43F2-AFC9-FDD9589FD2C3}` 就是一个 Simulator 文件名，对应 `FeatureView` | 证明 Simulator GUID 是功能类标识 |
| ECM 服务配置 | `Intelect/INSITE/ECMServicesConfiguration.xml` | 整文件 XOR 0x25 后是路径配置：`Metadata.db`、`Simulators`、`INSITEParameters.cbf`、`bosch_download.cbf`。默认协议字段写的是 `ICL` | 不提供逐 ECU 的 J1939/J1708/UDS 归属。密码字段不抄进本文 |
| ECM 代码列表 | `Intelect/INSITE/ECMCodeList.dat` | XOR 0x25 后是产品 `ECMCODE`，没有 ECU 名到协议的表 | 不作为 ECU 清单 |
| DataPack 库 | `Metadata.db` | 加密 SQLite。用安装目录里的 `Cummins.INSITE.Kernel.MetadataServices.dll` `DatabaseReader` 只读打开 | ECU 名、模块号、故障组、协议枚举都来自这里 |
| FnP 库 | `Intelect/INSITE_DataPack/FnPDatabase.db` | 同一读取器可以打开。表是 `FEATURE_<模块号>`、`PARAMETER_<模块号>`，列是 featureID / featureEnable，没有 ECU 名 | 不新增 ECU |
| 打不开的库 | `EP&EPS.db`、`ECMImageAnalyzerData.db` | 同一读取器返回 `DatabaseConnectionFail` | 没有从这两份库取 ECU 名 |

`ProductInformation` 有 ECU 名 69 个（含 3 个非 ECU 标记），另有 469 个模块行的 ECU 名为空。`RomBootedRules` 另有 28 个只出现在该表的 ECU 名，DetectType 都是 200。`SmartDevices` 另有 1 个名称：Aftertreatment Diesel Exhaust Fluid Controller。

## 2. Simulators：84 个文件逐个归类

已归类 79 个（功能模拟器，不进 ECU 清单）。未确认 5 个（二进制，内容里没有 ECU 名）。合计 84。

| 文件 | 状态 | 归到哪里 | 证据 |
| --- | --- | --- | --- |
| `Child1Module.nms` | 未确认 | 不作为 ECU | Intelect/INSITE_DataPack/Simulators/Child1Module.nms is binary (869136 bytes) with no ECU name in the content. The file name is not used as an ECU name. |
| `Child2Module.nms` | 未确认 | 不作为 ECU | Intelect/INSITE_DataPack/Simulators/Child2Module.nms is binary (901264 bytes) with no ECU name in the content. The file name is not used as an ECU name. |
| `ParentModule.nms` | 未确认 | 不作为 ECU | Intelect/INSITE_DataPack/Simulators/ParentModule.nms is binary (842736 bytes) with no ECU name in the content. The file name is not used as an ECU name. |
| `PublicJ1939.nms` | 未确认 | 不作为 ECU | Intelect/INSITE_DataPack/Simulators/PublicJ1939.nms is binary (304 bytes) with no ECU name in the content. The file name is not used as an ECU name. |
| `SingleModule.nms` | 未确认 | 不作为 ECU | Intelect/INSITE_DataPack/Simulators/SingleModule.nms is binary (810656 bytes) with no ECU name in the content. The file name is not used as an ECU name. |
| `{035B2E37-A78B-4AF8-9305-263D970B5D33}.XML` | 已归类 | Aftertreatment Diesel Particulate Filter Regeneration | Intelect/INSITE_DataPack/Simulators/{035B2E37-A78B-4AF8-9305-263D970B5D33}.XML Feature Name='Aftertreatment Diesel Particulate Filter Regeneration'; CLSID also in Intelect/INSITE/ATRegeneration.dll |
| `{044EB50C-E6FA-48C2-B8E1-9917E6DE30A7}.xml` | 已归类 | AFTSCR System Cleaning Test | Intelect/INSITE_DataPack/Simulators/{044EB50C-E6FA-48C2-B8E1-9917E6DE30A7}.xml Feature Name='AFTSCR System Cleaning Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTSCRSystemCleaningTest.dll |
| `{050AC8BD-1DEF-4D78-92B8-FE306E965858}.xml` | 已归类 | Aftertreatment Engine Out NOx Sensor Test | Intelect/INSITE_DataPack/Simulators/{050AC8BD-1DEF-4D78-92B8-FE306E965858}.xml Feature Name='Aftertreatment Engine Out NOx Sensor Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentEngineOutNOxSensorTest.dll |
| `{05148535-0DD0-424D-A663-E02BD6302025}.xml` | 已归类 | Stop Start Service Inhibit | Intelect/INSITE_DataPack/Simulators/{05148535-0DD0-424D-A663-E02BD6302025}.xml Feature Name='Stop Start Service Inhibit'; CLSID also in Intelect/INSITE/Cummins.INSITE.StopStartServiceInhibit.dll |
| `{059F36B0-E19A-45C3-83D7-F0F186A03207}.xml` | 已归类 | Dual Fueling Table Override | Intelect/INSITE_DataPack/Simulators/{059F36B0-E19A-45C3-83D7-F0F186A03207}.xml Feature Name='Dual Fueling Table Override'; CLSID also in Intelect/INSITE/Cummins.INSITE.DualFuelingTableOverride.dll |
| `{05DC49DF-4A47-427E-BDFB-137A2CF4F541}.xml` | 已归类 | Aftertreatment Temperature Sensor Test | Intelect/INSITE_DataPack/Simulators/{05DC49DF-4A47-427E-BDFB-137A2CF4F541}.xml Feature Name='Aftertreatment Temperature Sensor Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentTemperatureSensorTest.dll |
| `{06993853-E51B-4C76-AA5D-4D2F65FEC4AF}.xml` | 已归类 | Air Handling Performance Test | Intelect/INSITE_DataPack/Simulators/{06993853-E51B-4C76-AA5D-4D2F65FEC4AF}.xml Feature Name='Air Handling Performance Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AirHandlingPerformanceTest.dll |
| `{07319C47-9EDC-4C95-952D-6D99708E1154}.xml` | 已归类 | Coolant Thermostat Actuator Test | Intelect/INSITE_DataPack/Simulators/{07319C47-9EDC-4C95-952D-6D99708E1154}.xml Feature Name='Coolant Thermostat Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.CoolantThermostatActuatorTest.dll |
| `{0C65B181-831B-43D8-B177-0636B71AAF5B}.xml` | 已归类 | HPCR Fuel Pump Performance Test | Intelect/INSITE_DataPack/Simulators/{0C65B181-831B-43D8-B177-0636B71AAF5B}.xml Feature Name='HPCR Fuel Pump Performance Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.HPCRFuelPumpPerformanceTest.dll |
| `{102B7FC3-EC81-45E4-9B35-69531A71C987}.xml` | 已归类 | EGR Delta Pressure Zero Auto Test | Intelect/INSITE_DataPack/Simulators/{102B7FC3-EC81-45E4-9B35-69531A71C987}.xml Feature Name='EGR Delta Pressure Zero Auto Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.EGRDeltaPressureAutoZeroTest.dll |
| `{10805A89-F4E9-4AE7-AEA6-096328331EB5}.xml` | 已归类 | AdefSystemLeakTestVer2 | Intelect/INSITE_DataPack/Simulators/{10805A89-F4E9-4AE7-AEA6-096328331EB5}.xml Feature Name='AdefSystemLeakTestVer2'; CLSID also in Intelect/INSITE/Cummins.INSITE.AdefSystemLeakTestVer2.dll |
| `{12F25F2E-894D-4D23-8C10-90B5504C1E46}.xml` | 已归类 | Aftertreatment Shutoff Valve and Injector Override Test | Intelect/INSITE_DataPack/Simulators/{12F25F2E-894D-4D23-8C10-90B5504C1E46}.xml Feature Name='Aftertreatment Shutoff Valve and Injector Override Test'; CLSID also in Intelect/INSITE/ATInjectorSOVOverrideGTIS45.dll |
| `{1582BCFC-EDE9-4690-A896-3494ABA9C0B6}.xml` | 已归类 | Disel Exhaust Fluid Doser Pump Air Solenoid Click Test | Intelect/INSITE_DataPack/Simulators/{1582BCFC-EDE9-4690-A896-3494ABA9C0B6}.xml Feature Name='Disel Exhaust Fluid Doser Pump Air Solenoid Click Test'; CLSID also in Intelect/INSITE/UDPASolenoidClickGTIS45.dll |
| `{1C77E7AF-4867-490A-B391-A87D30B6640E}.XML` | 已归类 | Charge Throttle Actuator Test | Intelect/INSITE_DataPack/Simulators/{1C77E7AF-4867-490A-B391-A87D30B6640E}.XML Feature Name='Charge Throttle Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.ChargeThrottleActuatorTest.dll |
| `{1E3F5E36-F241-4C0B-BE40-3A37B5E575C9}.xml` | 已归类 | Fuel Shutoff Valve Override Test | Intelect/INSITE_DataPack/Simulators/{1E3F5E36-F241-4C0B-BE40-3A37B5E575C9}.xml Feature Name='Fuel Shutoff Valve Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.FuelShutoffValveOverrideTest.dll |
| `{29DB465F-A3C7-436E-8F00-AF3E04561725}.xml` | 已归类 | Automatic Engine Stop Inhibit History | Intelect/INSITE_DataPack/Simulators/{29DB465F-A3C7-436E-8F00-AF3E04561725}.xml Feature Name='Automatic Engine Stop Inhibit History'; CLSID also in Intelect/INSITE/Cummins.INSITE.AutomaticEngineStopInhibitHistory.dll |
| `{3471C60A-993E-49C9-977F-06966036FD15}.XML` | 已归类 | Cylinder Performance Test | Intelect/INSITE_DataPack/Simulators/{3471C60A-993E-49C9-977F-06966036FD15}.XML Feature Name='Cylinder Performance Test'; CLSID also in Intelect/INSITE/CylinderPerformanceGTIS45.dll |
| `{3C01542E-B6FB-4AB0-800A-3FCBAB7D3CD0}.XML` | 已归类 | Aftertreatment Diesel Exhaust Fluid Doser Air Valve Override Test | Intelect/INSITE_DataPack/Simulators/{3C01542E-B6FB-4AB0-800A-3FCBAB7D3CD0}.XML Feature Name='Aftertreatment Diesel Exhaust Fluid Doser Air Valve Override Test'; CLSID also in Intelect/INSITE/Cummins.Insite.AftertreatmentDEFDoserAirValveOverrideTest.dll |
| `{424695C7-F07B-4F70-A4D9-AA34B644D9E5}.xml` | 已归类 | Aftertreatment System Out NOx Sensor Test | Intelect/INSITE_DataPack/Simulators/{424695C7-F07B-4F70-A4D9-AA34B644D9E5}.xml Feature Name='Aftertreatment System Out NOx Sensor Test'; CLSID also in Intelect/INSITE/Cummins.Insite.AFTSystemOutNOxSensorTest.dll |
| `{491AB675-4A01-4ef9-A44D-78510EE95816}.XML` | 已归类 | Single Bank Cutout Test | Intelect/INSITE_DataPack/Simulators/{491AB675-4A01-4ef9-A44D-78510EE95816}.XML Feature Name='Single Bank Cutout Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.SingleBankCutoutTest.dll |
| `{4937F3D3-5AF6-4F1A-893E-239C3622014D}.xml` | 已归类 | Wastegate Control Valve Override Test | Intelect/INSITE_DataPack/Simulators/{4937F3D3-5AF6-4F1A-893E-239C3622014D}.xml Feature Name='Wastegate Control Valve Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.WastegateControlValveOverrideTest.dll |
| `{496A85FA-905A-44e9-ADAE-3F9172DFD212}.XML` | 已归类 | Dual Fan Clutch Test | Intelect/INSITE_DataPack/Simulators/{496A85FA-905A-44e9-ADAE-3F9172DFD212}.XML Feature Name='Dual Fan Clutch Test'; CLSID also in Intelect/INSITE/DFCControlTest.dll |
| `{49C114AC-EA42-4af6-81F3-D35198E59A1C}.XML` | 已归类 | Open Loop Mode Lock-In Test | Intelect/INSITE_DataPack/Simulators/{49C114AC-EA42-4af6-81F3-D35198E59A1C}.XML Feature Name='Open Loop Mode Lock-In Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.OlmLockInGtis45.dll |
| `{49D5F047-38EA-435E-BD95-BC19039E774B}.xml` | 已归类 | Compressor Bypass Valve Test | Intelect/INSITE_DataPack/Simulators/{49D5F047-38EA-435E-BD95-BC19039E774B}.xml Feature Name='Compressor Bypass Valve Test'; CLSID also in Intelect/INSITE/Cummins.Insite.CompressorBypassValveTest.dll |
| `{4aff699f-a027-4d76-a65b-0fb761637bb5}.XML` | 已归类 | ShutOffValveSolenoidActuatorTest | Intelect/INSITE_DataPack/Simulators/{4aff699f-a027-4d76-a65b-0fb761637bb5}.XML Feature Name='ShutOffValveSolenoidActuatorTest'; CLSID also in Intelect/INSITE/Cummins.Insite.ShutOffValveSolenoidActuatorTest.dll |
| `{4DA0CEEA-3F6B-4AE4-B7B2-EA72D08F0159}.xml` | 已归类 | Intake Throttle Actuator Test | Intelect/INSITE_DataPack/Simulators/{4DA0CEEA-3F6B-4AE4-B7B2-EA72D08F0159}.xml Feature Name='Intake Throttle Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.IntakeThrottleActuatorTest.dll |
| `{4DB49DF0-712A-4DC2-93AB-3126F54C86E9}.xml` | 已归类 | Engine Compression And Air Handling System Test | Intelect/INSITE_DataPack/Simulators/{4DB49DF0-712A-4DC2-93AB-3126F54C86E9}.xml Feature Name='Engine Compression And Air Handling System Test'; CLSID also in Intelect/INSITE/Cummins.Insite.EngineCompressionAndAirHandlingSystemTest.dll |
| `{4F62EF19-3C87-470b-948F-7B2692640672}.XML` | 已归类 | Aftertreatment Particulate Matter Sensor Regeneration | Intelect/INSITE_DataPack/Simulators/{4F62EF19-3C87-470b-948F-7B2692640672}.XML Feature Name='Aftertreatment Particulate Matter Sensor Regeneration'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTParticulateSensorRegen.dll |
| `{53F28EE8-7A78-4CE6-A77C-1E8CF1C3B6BB}.xml` | 已归类 | Fuel Control Valve Test | Intelect/INSITE_DataPack/Simulators/{53F28EE8-7A78-4CE6-A77C-1E8CF1C3B6BB}.xml Feature Name='Fuel Control Valve Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.FuelControlValveTest.dll |
| `{54C8164E-0D30-4505-819F-890E3B8F799A}.xml` | 已归类 | Intake Air Heater Override | Intelect/INSITE_DataPack/Simulators/{54C8164E-0D30-4505-819F-890E3B8F799A}.xml Feature Name='Intake Air Heater Override'; CLSID also in Intelect/INSITE/IntakeAirHeaterOverrideGTIS45.dll |
| `{54F06AF9-A83D-48B9-9A1A-6FC99688403C}.xml` | 已归类 | Hybrid Engine Start Stop Override | Intelect/INSITE_DataPack/Simulators/{54F06AF9-A83D-48B9-9A1A-6FC99688403C}.xml Feature Name='Hybrid Engine Start Stop Override'; CLSID also in Intelect/INSITE/Cummins.INSITE.EngineStartStopOverride.dll |
| `{56210532-CC43-4ED0-9B62-7489DF35C978}.XML` | 已归类 | Aftertreatment Diesel Exhaust Fluid Doser Pump Manual Override Test | Intelect/INSITE_DataPack/Simulators/{56210532-CC43-4ED0-9B62-7489DF35C978}.XML Feature Name='Aftertreatment Diesel Exhaust Fluid Doser Pump Manual Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftDEFDoserPumpManualOverrideTest.dll |
| `{5EE1F042-4352-4acc-993E-BF5BF94EC245}.XML` | 已归类 | Engine Protection Witness Test | Intelect/INSITE_DataPack/Simulators/{5EE1F042-4352-4acc-993E-BF5BF94EC245}.XML Feature Name='Engine Protection Witness Test'; CLSID also in Intelect/INSITE/EPWTest.dll |
| `{65FFC9B3-E078-4E61-B561-06CAAB0B4DE8}.XML` | 已归类 | Aftertreatment Diesel Exhaust Fluid System Leak Test | Intelect/INSITE_DataPack/Simulators/{65FFC9B3-E078-4E61-B561-06CAAB0B4DE8}.XML Feature Name='Aftertreatment Diesel Exhaust Fluid System Leak Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTDEFSystemLeakTest.dll |
| `{6C79353D-C426-496C-BCEB-5100A0377D22}.xml` | 已归类 | EGR Valve Actuator Test | Intelect/INSITE_DataPack/Simulators/{6C79353D-C426-496C-BCEB-5100A0377D22}.xml Feature Name='EGR Valve Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.EGRValveActuatorTest.dll |
| `{6D224987-C6F8-463F-B90B-CC4E06A6226E}.xml` | 已归类 | VGT Electronic Actuator Installation and Calibration | Intelect/INSITE_DataPack/Simulators/{6D224987-C6F8-463F-B90B-CC4E06A6226E}.xml Feature Name='VGT Electronic Actuator Installation and Calibration'; CLSID also in Intelect/INSITE/VGTElectronicActuatorTest.dll |
| `{6d6438c9-a5af-4fbf-b082-3155777a98a1}.XML` | 已归类 | CylinderBankCutoutTest | Intelect/INSITE_DataPack/Simulators/{6d6438c9-a5af-4fbf-b082-3155777a98a1}.XML Feature Name='CylinderBankCutoutTest'; CLSID also in Intelect/INSITE/Cummins.INSITE.CylinderBankCutoutTest.dll |
| `{6E35B6EA-5319-4735-A3F0-559083100BCC}.xml` | 已归类 | Coolant Heater Reset | Intelect/INSITE_DataPack/Simulators/{6E35B6EA-5319-4735-A3F0-559083100BCC}.xml Feature Name='Coolant Heater Reset'; CLSID also in Intelect/INSITE/Cummins.INSITE.CoolantHeaterReset.dll |
| `{6EA46992-C3ED-458F-ACB6-79D741E01EE4}.xml` | 已归类 | AFTSCRSystemHealthMonitor | Intelect/INSITE_DataPack/Simulators/{6EA46992-C3ED-458F-ACB6-79D741E01EE4}.xml Feature Name='AFTSCRSystemHealthMonitor'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTSCRSystemHealthMonitor.dll |
| `{702E84C4-8ACA-4061-87E1-CF7FE2E2B752}.xml` | 已归类 | Aftertreatment Hydrocarbon Doser System Test | Intelect/INSITE_DataPack/Simulators/{702E84C4-8ACA-4061-87E1-CF7FE2E2B752}.xml Feature Name='Aftertreatment Hydrocarbon Doser System Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftHydrocarbonDoserSysTest.dll |
| `{796DBDDB-A16B-45F2-9978-2BE1FF93C3DF}.xml` | 已归类 | Aftertreatment SCR Air Supply Valve Click Test - Right Bank | Intelect/INSITE_DataPack/Simulators/{796DBDDB-A16B-45F2-9978-2BE1FF93C3DF}.xml Feature Name='Aftertreatment SCR Air Supply Valve Click Test - Right Bank'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentSCRAirSupplyValveClickTestRightBank.dll |
| `{7A822A89-60D1-42E4-A53F-34ED470EB470}.xml` | 已归类 | HPCR Rapid Leak Test | Intelect/INSITE_DataPack/Simulators/{7A822A89-60D1-42E4-A53F-34ED470EB470}.xml Feature Name='HPCR Rapid Leak Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.HPCRRapidLeakTest.dll |
| `{7C42D800-2EF8-44CE-AE9E-3AB8FB5BFA07}.XML` | 已归类 | Centinel Operational Test | Intelect/INSITE_DataPack/Simulators/{7C42D800-2EF8-44CE-AE9E-3AB8FB5BFA07}.XML Feature Name='Centinel Operational Test'; CLSID also in Intelect/INSITE/CentinelOperationalTest.dll |
| `{7D149A66-8907-4DE2-B770-CB02E426519B}.XML` | 已归类 | AFTSCRMaintenance | Intelect/INSITE_DataPack/Simulators/{7D149A66-8907-4DE2-B770-CB02E426519B}.XML Feature Name='AFTSCRMaintenance'; CLSID also in Intelect/INSITE/Cummins.Insite.AFTSCRMaintenance.dll |
| `{86F01BD2-DDA1-4ADB-99C1-D320A1CF4C15}.XML` | 已归类 | StarterIntakeAirHeaterOverrideTest | Intelect/INSITE_DataPack/Simulators/{86F01BD2-DDA1-4ADB-99C1-D320A1CF4C15}.XML Feature Name='StarterIntakeAirHeaterOverrideTest'; CLSID also in Intelect/INSITE/Cummins.INSITE.StarterIntakeAirHeaterOverrideTest.dll |
| `{8F1A7C64-BCF2-4d41-A88D-9CB931A8DA68}.XML` | 已归类 | Gas Throttle Control Test | Intelect/INSITE_DataPack/Simulators/{8F1A7C64-BCF2-4d41-A88D-9CB931A8DA68}.XML Feature Name='Gas Throttle Control Test'; CLSID also in Intelect/INSITE/GasThrottleGTIS45.dll |
| `{906A5207-7050-4AA5-A045-B50B7EF405AC}.xml` | 已归类 | Ether Injection Test | Intelect/INSITE_DataPack/Simulators/{906A5207-7050-4AA5-A045-B50B7EF405AC}.xml Feature Name='Ether Injection Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.EtherInjectionTest.dll |
| `{909C9614-64F1-44E8-BB71-7F987884D3B4}.xml` | 已归类 | Engine Priming Pump Override Test | Intelect/INSITE_DataPack/Simulators/{909C9614-64F1-44E8-BB71-7F987884D3B4}.xml Feature Name='Engine Priming Pump Override Test'; CLSID also in Intelect/INSITE/Cummins.Insite.EnginePrimePumpOverrideTest.dll |
| `{916A4DC0-480B-4693-9D17-64DA17A66B56}.XML` | 已归类 | Fan Override Test | Intelect/INSITE_DataPack/Simulators/{916A4DC0-480B-4693-9D17-64DA17A66B56}.XML Feature Name='Fan Override Test'; CLSID also in Intelect/INSITE/FanOverrideTestGTIS.dll |
| `{93246CF9-EE6A-43CA-8EAB-B22C166184D0}.XML` | 已归类 | Open Loop Mode Lock-In Test | Intelect/INSITE_DataPack/Simulators/{93246CF9-EE6A-43CA-8EAB-B22C166184D0}.XML Feature Name='Open Loop Mode Lock-In Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.HPFSActuatorOverrideTest.dll |
| `{96C01203-489D-4915-A1C2-8311860F1557}.XML` | 已归类 | Aftertreatment SCR Catalyst Desulphurization | Intelect/INSITE_DataPack/Simulators/{96C01203-489D-4915-A1C2-8311860F1557}.XML Feature Name='Aftertreatment SCR Catalyst Desulphurization'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentSCDTest.dll |
| `{97B90419-B1B2-44E1-92D0-965BC22A33DB}.XML` | 已归类 | Diesel Exhaust Fluid Doser System Heater Test | Intelect/INSITE_DataPack/Simulators/{97B90419-B1B2-44E1-92D0-965BC22A33DB}.XML Feature Name='Diesel Exhaust Fluid Doser System Heater Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.DEFDoserSystemHeaterTest.dll |
| `{9C966BF7-7AF3-49BC-8703-B681FC1201C2}.xml` | 已归类 | Electronic Fuel Control Actuator Test | Intelect/INSITE_DataPack/Simulators/{9C966BF7-7AF3-49BC-8703-B681FC1201C2}.xml Feature Name='Electronic Fuel Control Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.ElectronicFuelControlActuatorTest.dll |
| `{A2DF1823-3BAB-44A4-AD66-F13B9E69DECE}.xml` | 已归类 | Thermal Management System Manual Deaeration | Intelect/INSITE_DataPack/Simulators/{A2DF1823-3BAB-44A4-AD66-F13B9E69DECE}.xml Feature Name='Thermal Management System Manual Deaeration'; CLSID also in Intelect/INSITE/Cummins.INSITE.ThermalManagementSystemManualDeaeration.dll |
| `{A611CE46-D20E-4F16-97B8-52424ED5D5CB}.xml` | 已归类 | VGT 2 Hysteresis Test | Intelect/INSITE_DataPack/Simulators/{A611CE46-D20E-4F16-97B8-52424ED5D5CB}.xml Feature Name='VGT 2 Hysteresis Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.VGT2HysteresisTest.dll |
| `{A63FF4E1-F5EE-418E-9A85-028AB3781271}.xml` | 已归类 | Battery Refrigerant Compressor Override Test | Intelect/INSITE_DataPack/Simulators/{A63FF4E1-F5EE-418E-9A85-028AB3781271}.xml Feature Name='Battery Refrigerant Compressor Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.BatteryRefrigerantCompressorOverrideTest.dll |
| `{a6ae3bec-4aea-4313-81f2-b6851ec13d83}.xml` | 已归类 | Aftertreatment Inducement Witness Test | Intelect/INSITE_DataPack/Simulators/{a6ae3bec-4aea-4313-81f2-b6851ec13d83}.xml Feature Name='Aftertreatment Inducement Witness Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentInducementWitnessTest.dll |
| `{A7D2C7B0-7490-4AA5-B418-4D26CF25EAB6}.xml` | 已归类 | Aftertreatment SCR Air Supply Valve Click Test  - Left Bank | Intelect/INSITE_DataPack/Simulators/{A7D2C7B0-7490-4AA5-B418-4D26CF25EAB6}.xml Feature Name='Aftertreatment SCR Air Supply Valve Click Test  - Left Bank'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentSCRAirSupplyValveClickTestLeftBank.dll |
| `{AAECA1A4-97F2-4DAE-9658-FA2E617B9F7D}.xml` | 已归类 | VGT2 Electronic Actuator Installation and Calibration | Intelect/INSITE_DataPack/Simulators/{AAECA1A4-97F2-4DAE-9658-FA2E617B9F7D}.xml Feature Name='VGT2 Electronic Actuator Installation and Calibration'; CLSID also in Intelect/INSITE/Cummins.INSITE.VGT2ElectronicActuatorInstallAndCalibration.dll |
| `{ADA9BFEC-6718-45DB-A8FF-91E2DBDA786F}.xml` | 已归类 | Fuel Level Override Test | Intelect/INSITE_DataPack/Simulators/{ADA9BFEC-6718-45DB-A8FF-91E2DBDA786F}.xml Feature Name='Fuel Level Override Test'; CLSID also in Intelect/INSITE/Cummins.Insite.FuelLevelOverrideTest.dll |
| `{B5D7A283-6601-47FE-81DC-602F640BD1E7}.XML` | 已归类 | AftertreatmentSCRSystemTest | Intelect/INSITE_DataPack/Simulators/{B5D7A283-6601-47FE-81DC-602F640BD1E7}.XML Feature Name='AftertreatmentSCRSystemTest'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentSCRSystemTest.dll |
| `{B6EDE2CE-4D76-43F2-AFC9-FDD9589FD2C3}.xml` | 已归类 | ECMDataExtraction | Intelect/INSITE_DataPack/Simulators/{B6EDE2CE-4D76-43F2-AFC9-FDD9589FD2C3}.xml Feature Name='ECMDataExtraction'; CLSID also in Intelect/INSITE/Cummins.INSITE.ECMDataExtraction.dll |
| `{B8A7EEF4-E84D-4EA2-9F3C-51421A54474C}.xml` | 已归类 | Exhaust Throttle Actuator Test | Intelect/INSITE_DataPack/Simulators/{B8A7EEF4-E84D-4EA2-9F3C-51421A54474C}.xml Feature Name='Exhaust Throttle Actuator Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.ExhaustThrottleActuatorTest.dll |
| `{BE94D2D7-0DBB-4C05-B1D4-3D9612E0AE48}.XML` | 已归类 | Aftertreatment Particulate Matter Sensor Regeneration ver2 | Intelect/INSITE_DataPack/Simulators/{BE94D2D7-0DBB-4C05-B1D4-3D9612E0AE48}.XML Feature Name='Aftertreatment Particulate Matter Sensor Regeneration ver2'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTParticulateMatterSensorRegenII.dll |
| `{bf8b9cfb-1b8a-4944-820f-9e07d9a0eb06}.xml` | 已归类 | Exhaust Throttle Actuator Install and Calibration | Intelect/INSITE_DataPack/Simulators/{bf8b9cfb-1b8a-4944-820f-9e07d9a0eb06}.xml Feature Name='Exhaust Throttle Actuator Install and Calibration'; CLSID also in Intelect/INSITE/Cummins.INSITE.ExtThrottleActuatorInstallCalibrateTest.dll |
| `{C738B7D1-83BE-435a-928C-0C1CD5F46630}.XML` | 已归类 | Cylinder Cutout Test | Intelect/INSITE_DataPack/Simulators/{C738B7D1-83BE-435a-928C-0C1CD5F46630}.XML Feature Name='Cylinder Cutout Test'; CLSID also in Intelect/INSITE/CylinderCutoutGTIS45.dll |
| `{C99D2F67-135D-4A6B-8F2B-E489EDC5F2BF}.xml` | 已归类 | Prelube Control | Intelect/INSITE_DataPack/Simulators/{C99D2F67-135D-4A6B-8F2B-E489EDC5F2BF}.xml Feature Name='Prelube Control'; CLSID also in Intelect/INSITE/Cummins.INSITE.PrelubeControl.dll |
| `{CB9A6AC8-1558-4BD8-A4FA-B50D9A856B85}.xml` | 已归类 | Exhaust Throttle Auto Zero Test | Intelect/INSITE_DataPack/Simulators/{CB9A6AC8-1558-4BD8-A4FA-B50D9A856B85}.xml Feature Name='Exhaust Throttle Auto Zero Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.ExhaustThrottleAutoZeroTest.dll |
| `{d36eaeef-2822-4362-a0fe-07fd3133df85}.xml` | 已归类 | Exhaust Throttle Hysteresis Test | Intelect/INSITE_DataPack/Simulators/{d36eaeef-2822-4362-a0fe-07fd3133df85}.xml Feature Name='Exhaust Throttle Hysteresis Test'; CLSID also in Intelect/INSITE/Cummins.Insite.ExhaustThrottleHysteresisTest.dll |
| `{D83C2867-98D4-49c2-BF1F-42D8BC22A328}.XML` | 已归类 | Heated Oxygen Sensor Test | Intelect/INSITE_DataPack/Simulators/{D83C2867-98D4-49c2-BF1F-42D8BC22A328}.XML Feature Name='Heated Oxygen Sensor Test'; CLSID also in Intelect/INSITE/HOSTestGTIS45.dll |
| `{DC70CC1B-AA09-4FAA-9F10-556352D4998F}.XML` | 已归类 | Diesel Exhaust Fluid Doser Pump Override Test | Intelect/INSITE_DataPack/Simulators/{DC70CC1B-AA09-4FAA-9F10-556352D4998F}.XML Feature Name='Diesel Exhaust Fluid Doser Pump Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.DEFDoserPumpOverrideTest.dll |
| `{DC7F060D-A3D6-41AB-8E0C-1AB233699AA1}.XML` | 已归类 | Diesel Exhaust Fluid Doser Pump Override Test | Intelect/INSITE_DataPack/Simulators/{DC7F060D-A3D6-41AB-8E0C-1AB233699AA1}.XML Feature Name='Diesel Exhaust Fluid Doser Pump Override Test'; CLSID also in Intelect/INSITE/UDPOTest.dll |
| `{E3C6F4F5-10C6-4C0E-9151-2C1D288EDB96}.xml` | 已归类 | AFTSCRSystemHealthMonitor | Intelect/INSITE_DataPack/Simulators/{E3C6F4F5-10C6-4C0E-9151-2C1D288EDB96}.xml Feature Name='AFTSCRSystemHealthMonitor'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTSCRSystemHealthMonitor.dll |
| `{E4091AD9-2E6F-41A2-96C7-00B2B7A61F7B}.XML` | 已归类 | Injector Check Valve Diagnostics Test | Intelect/INSITE_DataPack/Simulators/{E4091AD9-2E6F-41A2-96C7-00B2B7A61F7B}.XML Feature Name='Injector Check Valve Diagnostics Test'; CLSID also in Intelect/INSITE/InjectorCheckValveTest.dll |
| `{E4E2B4EB-39CA-49C6-999C-25307219CFB2}.xml` | 已归类 | Cooling Fans Control Test | Intelect/INSITE_DataPack/Simulators/{E4E2B4EB-39CA-49C6-999C-25307219CFB2}.xml Feature Name='Cooling Fans Control Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.CoolingFansControlTest.dll |
| `{e6412636-573d-466f-b6bb-b5e3bcd7942c}.xml` | 已归类 | Aftertreatment Current Based Particulate Matter Sensor Regeneration Test | Intelect/INSITE_DataPack/Simulators/{e6412636-573d-466f-b6bb-b5e3bcd7942c}.xml Feature Name='Aftertreatment Current Based Particulate Matter Sensor Regeneration Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.AFTCBPMatterSensorRegenerationTest.dll |
| `{ECC2A9FF-51F8-49A3-B98A-19681AE36CA9}.xml` | 已归类 | Engine Fuel Supply Pump Override Test | Intelect/INSITE_DataPack/Simulators/{ECC2A9FF-51F8-49A3-B98A-19681AE36CA9}.xml Feature Name='Engine Fuel Supply Pump Override Test'; CLSID also in Intelect/INSITE/Cummins.INSITE.EngineFuelSupplyPumpOverrideTest.dll |
| `{EE138E3A-850F-4c1e-89DA-B69AAA1C351E}.xml` | 已归类 | Idle Shutdown Override | Intelect/INSITE_DataPack/Simulators/{EE138E3A-850F-4c1e-89DA-B69AAA1C351E}.xml Feature Name='Idle Shutdown Override'; CLSID also in Intelect/INSITE/IdleShutdownOverride.dll |
| `{F8A1C4B9-FC2A-4562-9335-168C491C1892}.XML` | 已归类 | AftertreatmentDEFPumpHeaterTest | Intelect/INSITE_DataPack/Simulators/{F8A1C4B9-FC2A-4562-9335-168C491C1892}.XML Feature Name='AftertreatmentDEFPumpHeaterTest'; CLSID also in Intelect/INSITE/Cummins.INSITE.AftertreatmentDEFPumpHeaterTest.dll |

5 个 `.nms`（`Child1Module`、`Child2Module`、`ParentModule`、`PublicJ1939`、`SingleModule`）文件名看起来像角色或协议，但内容不是可读 XML，不能把文件名当成 ECU。它们记为未确认。

## 3. ECU 基础变体清单

清单内 95 个。每个名字都能指回 `ProductInformation.ECUName`、`RomBootedRules.ECUName` 或 `SmartDevices.Name`。基础变体用这个名字；变体是该名字下的 ModuleType / ECUType。

同一 ModuleType 被两个名字共用的，两份清单都保留，不把模块判给其中一边：

- ModuleType 130、131、490：`CM552` 与 `CM552 Left CM552 Right`
- ModuleType 470：`SSM558` 与 `CM556`

两边表都有的 20 个 ModuleType，ECU 名一致，没有冲突。

| ECU 名 | ODX 短名 | 模块数 | 协议 | 故障组 | 来源 |
| --- | --- | ---: | --- | --- | --- |
| 2880D | `ECU_2880D` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| Aftertreatment Diesel Exhaust Fluid Controller | `ECU_Aftertreatment_Diesel_Exhaust_Fluid_Controller` | 1 | 未确认 | 无 | Metadata.db:SmartDevices[SourceAddress=61, ECUType=2000, DetectType=2000].Name |
| CM1881A | `ECU_CM1881A` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM1881B | `ECU_CM1881B` | 1 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM1881D | `ECU_CM1881D` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM1940 | `ECU_CM1940` | 3 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2150C | `ECU_CM2150C` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2150D | `ECU_CM2150D` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2150E | `ECU_CM2150E` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2180A | `ECU_CM2180A` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2220 | `ECU_CM2220` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2220C | `ECU_CM2220C` | 7 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2220E | `ECU_CM2220E` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2220Y2 | `ECU_CM2220Y2` | 1 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2250 | `ECU_CM2250` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2330 | `ECU_CM2330` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2350 | `ECU_CM2350` | 4 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName |
| CM2350A | `ECU_CM2350A` | 19 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2350B | `ECU_CM2350B` | 1 | CPP | 无 | Metadata.db:RomBootedRules.ECUName |
| CM2350G | `ECU_CM2350G` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2358 | `ECU_CM2358` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2358B | `ECU_CM2358B` | 6 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2380A | `ECU_CM2380A` | 5 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2380Z2 | `ECU_CM2380Z2` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2450A | `ECU_CM2450A` | 13 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2450E | `ECU_CM2450E` | 15 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2450G | `ECU_CM2450G` | 58 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2450H | `ECU_CM2450H` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2450J | `ECU_CM2450J` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2450K | `ECU_CM2450K` | 7 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2450L | `ECU_CM2450L` | 28 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2458 | `ECU_CM2458` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2491 | `ECU_CM2491` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2620 | `ECU_CM2620` | 3 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName |
| CM2620A | `ECU_CM2620A` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2620A1 | `ECU_CM2620A1` | 7 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2620C1 | `ECU_CM2620C1` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2620D1 | `ECU_CM2620D1` | 12 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2620D2 | `ECU_CM2620D2` | 11 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2620E2 | `ECU_CM2620E2` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2620Y1 | `ECU_CM2620Y1` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2621X1 | `ECU_CM2621X1` | 6 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2621X2 | `ECU_CM2621X2` | 8 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670A | `ECU_CM2670A` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2670B | `ECU_CM2670B` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2670C | `ECU_CM2670C` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670C1 | `ECU_CM2670C1` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670D | `ECU_CM2670D` | 5 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670D1 | `ECU_CM2670D1` | 6 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670D2 | `ECU_CM2670D2` | 8 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670E | `ECU_CM2670E` | 15 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670E1 | `ECU_CM2670E1` | 28 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670E2 | `ECU_CM2670E2` | 30 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670F | `ECU_CM2670F` | 6 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670F1 | `ECU_CM2670F1` | 8 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670F2 | `ECU_CM2670F2` | 6 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670H2 | `ECU_CM2670H2` | 1 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670I1 | `ECU_CM2670I1` | 1 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670J2 | `ECU_CM2670J2` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2670K2 | `ECU_CM2670K2` | 63 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2670Y | `ECU_CM2670Y` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2850 | `ECU_CM2850` | 1 | CPP | 无 | Metadata.db:RomBootedRules.ECUName |
| CM2850C | `ECU_CM2850C` | 4 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2880 | `ECU_CM2880` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName |
| CM2880A | `ECU_CM2880A` | 3 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2880B | `ECU_CM2880B` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2880C | `ECU_CM2880C` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2880E | `ECU_CM2880E` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2880H | `ECU_CM2880H` | 2 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM2880I | `ECU_CM2880I` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM2940 | `ECU_CM2940` | 2 | 未确认 | 137 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM3230 | `ECU_CM3230` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM400 | `ECU_CM400` | 3 | 未确认 | 5 61 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM420 | `ECU_CM420` | 4 | 未确认 | 6 20 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM500 | `ECU_CM500` | 6 | 未确认 | 0 14 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM5190 | `ECU_CM5190` | 1 | CPP | 无 | Metadata.db:RomBootedRules.ECUName |
| CM550 | `ECU_CM550` | 6 | 未确认 | 18 69 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM551 | `ECU_CM551` | 2 | 未确认 | 19 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM552 | `ECU_CM552` | 5 | 未确认 | 0 130 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM552 Left CM552 Right | `ECU_CM552_Left_CM552_Right` | 3 | 未确认 | 0 130 | Metadata.db:ProductInformation.ECUName |
| CM554 | `ECU_CM554` | 4 | 未确认 | 47 81 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM556 | `ECU_CM556` | 4 | 未确认 | 0 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM570 | `ECU_CM570` | 9 | 未确认 | 39 59 71 75 76 90 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM700/CM2358 | `ECU_CM700_CM2358` | 11 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM800 | `ECU_CM800` | 2 | 未确认 | 0 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM850 | `ECU_CM850` | 7 | 未确认 | 0 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM870 | `ECU_CM870` | 5 | 未确认 | 0 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM871 | `ECU_CM871` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CM875 | `ECU_CM875` | 2 | 未确认 | 0 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| CM876 | `ECU_CM876` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| CMM1881E | `ECU_CMM1881E` | 1 | CPP | 135 | Metadata.db:RomBootedRules.ECUName |
| ECM-B | `ECU_ECM_B` | 5 | 未确认 | 4 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| ECM-C | `ECU_ECM_C` | 3 | 未确认 | 12 15 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |
| SSM558 | `ECU_SSM558` | 1 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName |
| SSM558/CM2358 | `ECU_SSM558_CM2358` | 19 | 未确认 | 135 | Metadata.db:ProductInformation.ECUName; Metadata.db:RomBootedRules.ECUName |

模块号、DetectType、GTIS 级别、ProductId、ECUId 的全量列表在 `ecu_diag_layer.xml` 的每个 `ECU` 下。

### 3.1 有名字但不进入 ECU 清单

| 名字 | 原因 |
| --- | --- |
| Multi Module | ProductId BJD BJE SS2 SS3；营销名 INSITE Integrated Simulator - Multi Module。这是模拟器产品或非名称标记，不建诊断层 |
| No | ProductId BOQ；营销名 （无营销名）。这是模拟器产品或非名称标记，不建诊断层 |
| Single Module | ProductId SIM SS1；营销名 INSITE Integrated Simulator - Multi Module；INSITE Integrated Simulator - Single Module。这是模拟器产品或非名称标记，不建诊断层 |

`ProductInformation` 里 ECU 名为空的模块有 469 个。它们不生成 ECU，故障归属见第 5 节。

## 4. 协议归属

`ParameterToProtocol` 只有四种 Protocol，而且几乎都挂在默认 DetectType 上：

| Protocol | DetectType | 行数 | 能否落到某个 ECU |
| --- | ---: | ---: | --- |
| J1939 | 135 | 83 | 不能。135 是该列默认值，不是某个 ECU 的检测类型 |
| UDS | 135 | 7 | 不能，原因同上 |
| CLIPFORCVN | 135 | 1 | 不能，原因同上 |
| CPP | 200 | 3 | 可以，仅当这个 ECU 的全部 DetectType 都是 200 |

因此只有 28 个 ECU 写成协议 CPP：它们只出现在 `RomBootedRules`，DetectType=200，对得上 `ParameterToProtocol` 的 ParameterId 1、4003、4010。其余 ECU 的协议写未确认。

多数同时出现在两张表里的 ECU，`ProductInformation.DetectType` 是 135，`RomBootedRules.DetectType` 是 200。两套检测类型对不上同一种协议，所以不选边。

J1708 只出现在界面文案和 PreGTIS 枚举字符串里（`ColumnTranslations_ZH.xml` 的 `DataLinkJ1708`，连接管理 STRING 15004，`ECMServicesSetsPreGTIS45Resources` 的 STRING `2_0`）。没有任何 ECU 行把它当成协议，所以不建 J1708 协议层。

`SpecialFeatures` 资源 18004 的显示名是 “SAE J1939 Powertrain Control”，并带一串 DetectType。那是功能适用范围，不是 ECU 的唯一协议，因此没有把这些 ECU 改判成 J1939。

## 5. 故障、状态、身份、冻结帧归属

`FaultsInfoGroup` 把 ModuleType 映射到 24 个故障组。组内的 DTC 定义只放共享层一次。ECU 文件只引用自己模块所在的那些组，不复制 DTC。

| 组 | 引用它的 ECU 数 | 没有 ECU 名的模块数 | 处理 |
| ---: | ---: | ---: | --- |
| 0 | 8 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 4 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 5 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 6 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 12 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 14 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 15 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 18 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 19 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 20 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 39 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 47 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 59 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 61 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 69 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 71 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 75 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 76 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 81 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 90 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 103 | 0 | 0 | 未分配：没有任何已确认 ECU 的模块落在这组，定义留在共享层，没有 ECU 引用 |
| 130 | 2 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |
| 135 | 76 | 464 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制；没有 ECU 名的模块保持未分配 |
| 137 | 1 | 0 | 共享层保留一份；列出的 ECU 用 PARENT-REF 引用，不复制 |

身份、状态、冻结帧：`Cummins.INSITE.CNL.FaultDataProvider.dll` 的 GTIS 读取参数 16786053（故障码 16786048、类型 16786047、计数 16786049），PreGTIS 读数组 1（199008/199009/199010）；冻结帧只看到按故障码读引擎小时（GTIS 操作 26 字段 16777244，PreGTIS 参数 9）。反编译结果里没有按 ECU 名或 ModuleType 分叉。这三条规则记为未分配，不挂到任何 ECU，也不挂到协议层。

## 6. 层结构和拆分规则

| 层 | 文件 | 放什么 | 不放什么 |
| --- | --- | --- | --- |
| 共享数据 | `odx/shared/MyCummins_SD.odx-d` | 每个故障组一个 `ECU-SHARED-DATA`，里面是该组的 DTC-DOP 和 DTC | 不按 ECU 复制 |
| 协议 | `odx/protocols/MyCummins_PR.odx-d` | J1939、UDS、CLIPFORCVN、CPP 四个 `PROTOCOL`，只保留协议名和证据说明 | 不写没有证据的服务、波特率、针脚 |
| 通信参数壳 | `odx/protocols/MyCummins_CPS.odx-d` | 空的 `COMPARAM-SPEC`。ODX 的 `PROTOCOL` 必须引用它 | 不填任何 COMPARAM 值 |
| ECU | `odx/ecus/<短名>.odx-d` | 一个 `BASE-VARIANT`，每个有证据的 ModuleType 一个 `ECU-VARIANT`。父引用只指向该 ECU 的故障组和已确认协议 | 不内嵌 DTC；协议未确认的不引用协议层 |

标识前缀：

- 共享数据 `id-mm-sd-g<组>`，DTC-DOP `id-mm-dtcdop-g<组>`，DTC `id-mm-dtc-g<组>-<故障码>`
- 协议 `id-mm-pr-<协议>`，通信参数壳 `id-mm-cps-unspecified`
- ECU 基础变体 `id-mm-ecu-<短名>-bv`，变体 `id-mm-ecu-<短名>-mt-<模块号>`

短名只用字母、数字和下划线。故障码数字本身不做全局 ID，避免和 DOP、层元素撞车。

## 7. 明确没做的事

- 没有按 J1939/J1708/UDS 三个按钮造 ECU。
- 没有把 Simulator GUID 或 `.nms` 文件名写成 ECU。
- 没有把 `No`、`Multi Module`、`Single Module` 写成 ECU。
- 没有从 `CM700/CM2358` 这种组合名里再拆出一个数据库里不存在的单独 ECU。
- 没有为 J1708 建协议层。
- 没有新增 JSON 数据文件。

