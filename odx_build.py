#!/usr/bin/env python3
"""Build and validate the MyCummins ODX 2.2.0 package.

The generated ODX-D files are the only diagnostic data format for MyCummins.
No JSON data files are written by this script.
"""

from __future__ import annotations

import argparse
import os
import sys
import zipfile
from pathlib import Path

from lxml import etree

HERE = Path(__file__).resolve().parent
FAULT_MODEL = HERE / "fault_code_model.xml"
ODX_DIR = HERE / "odx"
SHARED_DIR = ODX_DIR / "shared"
ECU_DIR = ODX_DIR / "ecus"
PDX_PATH = ODX_DIR / "MyCummins.pdx"

DEFAULT_SCHEMA = Path(
    r"C:\Program Files (x86)\Softing\Diagnostic Tool Set 8\8.16\bin\odx_220.xsd"
)
SCHEMA_PATH = Path(os.environ.get("ODX_SCHEMA", str(DEFAULT_SCHEMA)))

XSI_NS = "http://www.w3.org/2001/XMLSchema-instance"

LAYER_FILE = HERE / "ecu_diag_layer.xml"
PROTO_DIR = ODX_DIR / "protocols"
COMPARAM_SHORT = "CPS_UNSPECIFIED"
COMPARAM_ID = "id-mm-cps-unspecified"
PROTOCOL_CONTAINER = "MyCummins_PR"

# Optional extraction rules. Identity/status/freeze-frame rules are unassigned
# to an ECU, so this stays empty until a later change supplies per-ECU evidence.
EXTRACTION_RULES: dict[str, list[tuple[str, int, int, int, str]]] = {}

VALID_FIELDS = {"SPN", "FMI", "FMI2", "PID", "SID", "LAMP"}


def load_fault_model() -> tuple[dict[str, dict[str, str]], list[dict[str, object]]]:
    """Read the fault code model definition (fault_code_model.xml)."""
    if not FAULT_MODEL.exists():
        raise FileNotFoundError(f"Fault code model not found: {FAULT_MODEL}")
    root = etree.parse(str(FAULT_MODEL)).getroot()
    groups: dict[str, dict[str, str]] = {}
    for node in root.find("GROUPS").findall("GROUP"):
        group_id = node.get("ID") or ""
        if not group_id.isdigit():
            raise ValueError(f"Invalid group id in fault model: {group_id!r}")
        groups[group_id] = {
            "id": group_id,
            "module_types": node.get("MODULE-TYPES") or "",
            "source": node.get("SOURCE") or "",
        }
    faults: list[dict[str, object]] = []
    for node in root.find("FAULTS").findall("FAULT"):
        group_id = node.get("GROUP") or ""
        code = node.get("CODE") or ""
        resource_id = node.get("RESOURCE-ID") or ""
        if group_id not in groups:
            raise ValueError(f"Fault {code} references unknown group {group_id!r}")
        if not code.isdigit() or not resource_id.isdigit():
            raise ValueError(f"Invalid fault code/resource id: {code!r}/{resource_id!r}")
        text_el = node.find("TEXT[@LANG='ZH']")
        if text_el is None or text_el.text is None:
            raise ValueError(f"Fault group {group_id} code {code} has no Chinese description")
        fields: list[dict[str, str]] = []
        for field_el in node.findall("FIELD"):
            name = field_el.get("NAME") or ""
            value = field_el.get("VALUE")
            if name not in VALID_FIELDS:
                raise ValueError(f"Unknown field {name!r} on fault {group_id}/{code}")
            if value is None or value == "":
                raise ValueError(f"Empty field {name} on fault {group_id}/{code}")
            fields.append({"name": name, "value": value, "source": field_el.get("SOURCE") or ""})
        faults.append(
            {
                "group": group_id,
                "code": code,
                "resource_id": resource_id,
                "source": node.get("SOURCE") or "",
                "text": text_el.text,
                "text_source": text_el.get("SOURCE") or "",
                "fields": fields,
            }
        )
    return groups, faults


def load_ecu_layer() -> tuple[list[dict[str, str]], list[dict[str, object]]]:
    """Read the ECU/layer definition. This is XML, not JSON."""
    if not LAYER_FILE.exists():
        raise FileNotFoundError(f"ECU diagnostic layer definition not found: {LAYER_FILE}")
    root = etree.parse(str(LAYER_FILE)).getroot()
    if root.tag != "ECU-DIAG-LAYER":
        raise ValueError(f"Unexpected layer root: {root.tag}")
    protocols: list[dict[str, str]] = []
    seen_protocols: set[str] = set()
    for node in root.find("PROTOCOLS").findall("PROTOCOL"):
        protocol_id = node.get("ID") or ""
        short = node.get("SHORT-NAME") or ""
        if not protocol_id or not short or protocol_id in seen_protocols:
            raise ValueError(f"Invalid protocol entry: {protocol_id!r}/{short!r}")
        seen_protocols.add(protocol_id)
        protocols.append(
            {
                "id": protocol_id,
                "short": short,
                "note": (node.findtext("NOTE") or "").strip(),
                "evidence": (node.findtext("EVIDENCE") or "").strip(),
            }
        )
    ecus: list[dict[str, object]] = []
    seen_names: set[str] = set()
    for node in root.find("ECUS").findall("ECU"):
        name = node.get("NAME") or ""
        short = node.get("SHORT-NAME") or ""
        protocol = node.get("PROTOCOL") or ""
        if not name or not short or short in seen_names:
            raise ValueError(f"Invalid ECU entry: {name!r}/{short!r}")
        if protocol and protocol not in seen_protocols:
            raise ValueError(f"ECU {name} references unknown protocol {protocol}")
        modules = (node.findtext("MODULE-TYPES") or "").split()
        groups = (node.findtext("FAULT-GROUPS") or "").split()
        if len(modules) != len(set(modules)):
            raise ValueError(f"ECU {name} repeats a module type")
        seen_names.add(short)
        ecus.append(
            {
                "name": name,
                "short": short,
                "protocol": protocol,
                "modules": modules,
                "groups": groups,
            }
        )
    if not ecus:
        raise ValueError("ECU layer definition has no ECUs")
    return protocols, ecus


def _add(parent: etree._Element, tag: str, text: str | None = None, **attrs: str) -> etree._Element:
    el = etree.SubElement(parent, tag, attrs)
    if text is not None:
        el.text = text
    return el


def build_shared_odx(
    groups: dict[str, dict[str, str]], faults: list[dict[str, object]]
) -> bytes:
    odx = etree.Element(
        "ODX",
        {"MODEL-VERSION": "2.2.0"},
        nsmap={"xsi": XSI_NS},
    )
    odx.set(f"{{{XSI_NS}}}noNamespaceSchemaLocation", "odx_220.xsd")
    container = _add(odx, "DIAG-LAYER-CONTAINER", ID="id-mm-container-shared", OID="id-mm-container-shared")
    _add(container, "SHORT-NAME", "MyCummins_SD")
    _add(container, "LONG-NAME", "MyCummins Shared Diagnostic Data")
    shared_datas = _add(container, "ECU-SHARED-DATAS")

    faults_by_group: dict[str, list[dict[str, object]]] = {}
    for fault in faults:
        faults_by_group.setdefault(str(fault["group"]), []).append(fault)

    for group_id in sorted(groups, key=int):
        group = groups[group_id]
        slug = f"g{group_id}"
        # One shared data per fault group. ECU files reference only their groups,
        # so the DTC/DOP definition stays here exactly once.
        shared = _add(
            shared_datas,
            "ECU-SHARED-DATA",
            ID=f"id-mm-sd-{slug}",
            OID=f"id-mm-sd-{slug}",
        )
        _add(shared, "SHORT-NAME", f"SD_{slug.upper()}")
        _add(shared, "LONG-NAME", f"MyCummins shared DTC group {group_id}")
        dictionary = _add(shared, "DIAG-DATA-DICTIONARY-SPEC")
        dtc_dops = _add(dictionary, "DTC-DOPS")
        dop = _add(
            dtc_dops,
            "DTC-DOP",
            ID=f"id-mm-dtcdop-{slug}",
            OID=f"id-mm-dtcdop-{slug}",
        )
        _add(dop, "SHORT-NAME", f"DTC_DOP_G{group_id}")
        _add(dop, "LONG-NAME", f"MyCummins DTC DOP module group {group_id}")
        desc = _add(dop, "DESC")
        _add(desc, "p").text = (
            f"Fault codes from Metadata.db FaultInfoGroup_{group_id}; "
            f"module types: {group['module_types']}"
        )
        group_sdg = _add(_add(dop, "SDGS"), "SDG", SI="FAULT-CODE-MODEL-GROUP")
        _add(group_sdg, "SD", group["source"], TI="SOURCE")
        _add(group_sdg, "SD", group["module_types"], TI="MODULE-TYPES")
        coded = _add(dop, "DIAG-CODED-TYPE")
        coded.set(f"{{{XSI_NS}}}type", "STANDARD-LENGTH-TYPE")
        coded.set("BASE-DATA-TYPE", "A_UINT32")
        coded.set("BASE-TYPE-ENCODING", "NONE")
        _add(coded, "BIT-LENGTH", "32")
        phys = _add(dop, "PHYSICAL-TYPE")
        phys.set("BASE-DATA-TYPE", "A_UINT32")
        phys.set("DISPLAY-RADIX", "DEC")
        compu = _add(dop, "COMPU-METHOD")
        _add(compu, "CATEGORY", "IDENTICAL")
        dtcs = _add(dop, "DTCS")
        for fault in sorted(faults_by_group.get(group_id, []), key=lambda item: int(item["code"])):
            code = str(fault["code"])
            dtc = _add(
                dtcs,
                "DTC",
                ID=f"id-mm-dtc-{slug}-{code}",
                OID=f"id-mm-dtc-{slug}-{code}",
            )
            _add(dtc, "SHORT-NAME", f"DTC_G{group_id}_{code}")
            _add(dtc, "TROUBLE-CODE", code)
            _add(dtc, "DISPLAY-TROUBLE-CODE", code)
            _add(dtc, "TEXT", str(fault["text"]))
            fields = fault["fields"]
            if fields:
                fault_sdg = _add(_add(dtc, "SDGS"), "SDG", SI="FAULT-CODE-MODEL")
                _add(fault_sdg, "SD", str(fault["source"]), TI="SOURCE")
                for field in fields:
                    sd = _add(fault_sdg, "SD", str(field["value"]), TI=str(field["name"]))
                    if field["source"]:
                        sd.set("SI", str(field["source"]))
    return etree.tostring(odx, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def build_fault_element_odx() -> bytes:
    """ODX structure for one fault-array element returned by parameter 16786053.

    Offsets are bytes, confirmed by iclb.dll iclTypeSize (integer width 4, no shift).
    This is the data-service element, not a raw J1939/J1708/UDS bus frame.
    """
    odx = etree.Element("ODX", {"MODEL-VERSION": "2.2.0"}, nsmap={"xsi": XSI_NS})
    odx.set(f"{{{XSI_NS}}}noNamespaceSchemaLocation", "odx_220.xsd")
    container = _add(odx, "DIAG-LAYER-CONTAINER", ID="id-mm-container-fault-element", OID="id-mm-container-fault-element")
    _add(container, "SHORT-NAME", "MyCummins_FaultElement")
    _add(container, "LONG-NAME", "MyCummins Fault Array Element")
    shared_datas = _add(container, "ECU-SHARED-DATAS")
    shared = _add(shared_datas, "ECU-SHARED-DATA", ID="id-mm-sd-fault-element", OID="id-mm-sd-fault-element")
    _add(shared, "SHORT-NAME", "SD_FAULT_ELEMENT")
    _add(shared, "LONG-NAME", "Fault array element layout")
    desc = _add(shared, "DESC")
    _add(desc, "p").text = (
        "One element of parameter 16786053 (TokensMapping array id 1). "
        "ism40.cic offset 86804: token 199008 at byte 8, token 199009 at byte 12, token 199010 at byte 16. "
        "Each field is 4 bytes, little-endian. "
        "The 4-byte value at byte 8 is the FaultCode used as TROUBLE-CODE in MyCummins_SD. "
        "Fault type 1 means Active, any other value means Inactive. "
        "The bus frame that fills this element is not in this structure: DataService.ReadParameter has no method body."
    )
    dictionary = _add(shared, "DIAG-DATA-DICTIONARY-SPEC")
    props = _add(dictionary, "DATA-OBJECT-PROPS")
    dop = _add(props, "DATA-OBJECT-PROP", ID="id-mm-dop-uint32-le", OID="id-mm-dop-uint32-le")
    _add(dop, "SHORT-NAME", "DOP_UINT32_LE")
    _add(dop, "LONG-NAME", "Unsigned 32-bit little-endian integer")
    compu = _add(dop, "COMPU-METHOD")
    _add(compu, "CATEGORY", "IDENTICAL")
    coded = _add(dop, "DIAG-CODED-TYPE")
    coded.set(f"{{{XSI_NS}}}type", "STANDARD-LENGTH-TYPE")
    coded.set("BASE-DATA-TYPE", "A_UINT32")
    coded.set("BASE-TYPE-ENCODING", "NONE")
    _add(coded, "BIT-LENGTH", "32")
    phys = _add(dop, "PHYSICAL-TYPE")
    phys.set("BASE-DATA-TYPE", "A_UINT32")
    phys.set("DISPLAY-RADIX", "DEC")
    structures = _add(dictionary, "STRUCTURES")
    structure = _add(structures, "STRUCTURE", ID="id-mm-struct-fault-element", OID="id-mm-struct-fault-element")
    _add(structure, "SHORT-NAME", "FaultArrayElement")
    _add(structure, "LONG-NAME", "INSITE fault array element")
    params = _add(structure, "PARAMS")
    fields = (
        ("FaultCode", "fault-code", "8", "Fault code, token 199008, parameter 16786048"),
        ("FaultType", "fault-type", "12", "Fault type, token 199009, parameter 16786047; 1 is Active"),
        ("FaultCount", "fault-count", "16", "Occurrence count, token 199010 in the module record"),
    )
    for name, semantic, byte_pos, long_name in fields:
        param = _add(params, "PARAM", SEMANTIC=semantic)
        param.set(f"{{{XSI_NS}}}type", "VALUE")
        _add(param, "SHORT-NAME", name)
        _add(param, "LONG-NAME", long_name)
        _add(param, "BYTE-POSITION", byte_pos)
        _add(param, "BIT-POSITION", "0")
        ref = _add(param, "DOP-REF")
        ref.set("ID-REF", "id-mm-dop-uint32-le")
    return etree.tostring(odx, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def _odx_root() -> etree._Element:
    odx = etree.Element(
        "ODX",
        {"MODEL-VERSION": "2.2.0"},
        nsmap={"xsi": XSI_NS},
    )
    odx.set(f"{{{XSI_NS}}}noNamespaceSchemaLocation", "odx_220.xsd")
    return odx


def _ecu_token(short_name: str) -> str:
    if not short_name.startswith("ECU_") or len(short_name) < 5:
        raise ValueError(f"ECU short name must start with ECU_: {short_name}")
    return short_name[4:].lower()


def build_comparam_odx() -> bytes:
    """Empty comparam spec. PROTOCOL requires the reference; no values were evidenced."""
    odx = _odx_root()
    spec = _add(odx, "COMPARAM-SPEC", ID=COMPARAM_ID, OID=COMPARAM_ID)
    _add(spec, "SHORT-NAME", COMPARAM_SHORT)
    _add(spec, "LONG-NAME", "Unspecified communication parameters")
    desc = _add(spec, "DESC")
    _add(desc, "p").text = (
        "ODX PROTOCOL requires a COMPARAM-SPEC-REF. "
        "Metadata.db ParameterToProtocol does not provide baud, pins, or COMPARAM values, "
        "so this spec is intentionally empty."
    )
    return etree.tostring(odx, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def build_protocol_odx(protocols: list[dict[str, str]]) -> bytes:
    odx = _odx_root()
    container = _add(
        odx,
        "DIAG-LAYER-CONTAINER",
        ID="id-mm-container-pr",
        OID="id-mm-container-pr",
    )
    _add(container, "SHORT-NAME", PROTOCOL_CONTAINER)
    _add(container, "LONG-NAME", "MyCummins Protocol Layers")
    collection = _add(container, "PROTOCOLS")
    for protocol in protocols:
        token = protocol["id"].lower()
        layer = _add(
            collection,
            "PROTOCOL",
            ID=f"id-mm-pr-{token}",
            OID=f"id-mm-pr-{token}",
        )
        _add(layer, "SHORT-NAME", protocol["short"])
        _add(layer, "LONG-NAME", protocol["id"])
        desc = _add(layer, "DESC")
        _add(desc, "p").text = protocol["evidence"] or protocol["note"]
        ref = _add(
            layer,
            "COMPARAM-SPEC-REF",
            DOCREF=COMPARAM_SHORT,
            DOCTYPE="COMPARAM-SPEC",
            **{"ID-REF": COMPARAM_ID},
        )
        del ref
    return etree.tostring(odx, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def build_ecu_odx(ecu: dict[str, object], known_groups: set[str]) -> bytes:
    name = str(ecu["name"])
    short = str(ecu["short"])
    token = _ecu_token(short)
    protocol = str(ecu["protocol"] or "")
    groups = [str(group) for group in ecu["groups"]]
    modules = [str(module) for module in ecu["modules"]]
    for group in groups:
        if group not in known_groups:
            raise ValueError(f"ECU {name} references fault group {group} that is not in the fault model")
    odx = _odx_root()
    container = _add(
        odx,
        "DIAG-LAYER-CONTAINER",
        ID=f"id-mm-container-{token}",
        OID=f"id-mm-container-{token}",
    )
    _add(container, "SHORT-NAME", short)
    _add(container, "LONG-NAME", name)
    base_variants = _add(container, "BASE-VARIANTS")
    base_id = f"id-mm-ecu-{token}-bv"
    base = _add(base_variants, "BASE-VARIANT", ID=base_id, OID=base_id)
    _add(base, "SHORT-NAME", short)
    _add(base, "LONG-NAME", name)
    desc = _add(base, "DESC")
    if protocol:
        protocol_text = f"Confirmed protocol {protocol}."
    else:
        protocol_text = "Protocol unconfirmed; no protocol parent reference."
    _add(desc, "p").text = (
        f"ECU base variant {name}. {protocol_text} "
        "DTC definitions are referenced from the shared layer and are not copied here."
    )
    if groups or protocol:
        parents = _add(base, "PARENT-REFS")
        for group in groups:
            parent = _add(
                parents,
                "PARENT-REF",
                DOCREF="MyCummins_SD",
                DOCTYPE="CONTAINER",
                **{"ID-REF": f"id-mm-sd-g{group}"},
            )
            parent.set(f"{{{XSI_NS}}}type", "ECU-SHARED-DATA-REF")
        if protocol:
            parent = _add(
                parents,
                "PARENT-REF",
                DOCREF=PROTOCOL_CONTAINER,
                DOCTYPE="CONTAINER",
                **{"ID-REF": f"id-mm-pr-{protocol.lower()}"},
            )
            parent.set(f"{{{XSI_NS}}}type", "PROTOCOL-REF")
    if modules:
        variants = _add(container, "ECU-VARIANTS")
        for module in modules:
            variant_id = f"id-mm-ecu-{token}-mt-{module}"
            variant = _add(variants, "ECU-VARIANT", ID=variant_id, OID=variant_id)
            _add(variant, "SHORT-NAME", f"{short}_MT_{module}")
            _add(variant, "LONG-NAME", f"{name} module {module}")
            variant_parents = _add(variant, "PARENT-REFS")
            parent = _add(
                variant_parents,
                "PARENT-REF",
                DOCREF=short,
                DOCTYPE="CONTAINER",
                **{"ID-REF": base_id},
            )
            parent.set(f"{{{XSI_NS}}}type", "BASE-VARIANT-REF")
    return etree.tostring(odx, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def odx_files() -> list[Path]:
    result: list[Path] = []
    for folder in (SHARED_DIR, PROTO_DIR, ECU_DIR):
        if folder.exists():
            result.extend(sorted(folder.glob("*.odx-d")))
    return result


def validate_odx(paths: list[Path], schema_path: Path = SCHEMA_PATH) -> list[str]:
    if not schema_path.exists():
        return [f"ODX schema not found: {schema_path}"]
    schema = etree.XMLSchema(etree.parse(str(schema_path)))
    errors: list[str] = []
    docs: list[tuple[Path, etree._ElementTree]] = []
    ids: dict[str, Path] = {}
    docrefs: dict[str, Path] = {}

    for path in paths:
        try:
            tree = etree.parse(str(path))
        except etree.XMLSyntaxError as exc:
            errors.append(f"{path.name}: XML syntax error: {exc}")
            continue
        docs.append((path, tree))
        if not schema.validate(tree):
            for entry in schema.error_log:
                errors.append(f"{path.name}: line {entry.line}: {entry.message}")
        root = tree.getroot()
        if root.tag != "ODX" or root.get("MODEL-VERSION") != "2.2.0":
            errors.append(f"{path.name}: expected ODX MODEL-VERSION 2.2.0")
        for el in root.iter():
            element_id = el.get("ID")
            if element_id:
                if element_id in ids:
                    errors.append(
                        f"{path.name}: duplicate ID '{element_id}' (also in {ids[element_id].name})"
                    )
                else:
                    ids[element_id] = path
            if el.tag in {"DIAG-LAYER-CONTAINER", "COMPARAM-SPEC"}:
                sn = el.find("SHORT-NAME")
                if sn is not None and sn.text:
                    docrefs[sn.text] = path
        if "ecus" in path.parts or path.parent.name == "protocols":
            if tree.getroot().find(".//DTC") is not None:
                errors.append(f"{path.name}: DTC definitions must stay in the shared layer")

    for path, tree in docs:
        for el in tree.getroot().iter():
            ref = el.get("ID-REF")
            if ref and ref not in ids:
                errors.append(f"{path.name}: unresolved ID-REF '{ref}'")
            docref = el.get("DOCREF")
            if docref and docref not in docrefs:
                errors.append(f"{path.name}: unresolved DOCREF '{docref}'")

    if not paths:
        errors.append("No .odx-d files found to validate")
    return errors


def build_pdx_catalog(paths: list[Path]) -> bytes:
    catalog = etree.Element(
        "CATALOG",
        {"F-DTD-VERSION": "ODX-2.2.0"},
        nsmap={"xsi": XSI_NS},
    )
    catalog.set(f"{{{XSI_NS}}}noNamespaceSchemaLocation", "odx-cc_220.xsd")
    _add(catalog, "SHORT-NAME", "MyCummins")
    ablocks = _add(catalog, "ABLOCKS")
    ablock = _add(ablocks, "ABLOCK", UPD="NEW")
    _add(ablock, "SHORT-NAME", "DiagData")
    _add(ablock, "CATEGORY", "ODX-DATA")
    files = _add(ablock, "FILES")
    for path in paths:
        file_el = _add(files, "FILE", path.name)
        file_el.set("MIME-TYPE", "text/xml")
    return etree.tostring(catalog, xml_declaration=True, encoding="UTF-8", pretty_print=True)


def validate_pdx_catalog(catalog_bytes: bytes) -> list[str]:
    cc_schema_path = SCHEMA_PATH.with_name("odx-cc_220.xsd")
    if not cc_schema_path.exists():
        return []
    schema = etree.XMLSchema(etree.parse(str(cc_schema_path)))
    doc = etree.fromstring(catalog_bytes)
    if schema.validate(doc):
        return []
    return [
        f"index.xml: line {entry.line}: {entry.message}"
        for entry in schema.error_log
    ]


def build_pdx(paths: list[Path], pdx_path: Path = PDX_PATH) -> None:
    catalog = build_pdx_catalog(paths)
    catalog_errors = validate_pdx_catalog(catalog)
    if catalog_errors:
        raise ValueError("; ".join(catalog_errors))
    with zipfile.ZipFile(pdx_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        zf.writestr("index.xml", catalog)
        for path in paths:
            zf.write(path, arcname=path.name)


def build() -> int:
    try:
        groups, faults = load_fault_model()
    except (OSError, ValueError, etree.XMLSyntaxError) as exc:
        print(f"Fault code model error: {exc}", file=sys.stderr)
        return 1
    if not faults:
        print("No fault codes found in fault model", file=sys.stderr)
        return 1

    try:
        protocols, ecus = load_ecu_layer()
    except (OSError, ValueError, etree.XMLSyntaxError) as exc:
        print(f"ECU layer definition error: {exc}", file=sys.stderr)
        return 1
    for ecu in ecus:
        unknown = [group for group in ecu["groups"] if str(group) not in groups]
        if unknown:
            print(
                f"ECU {ecu['name']} references unknown fault groups: {', '.join(unknown)}",
                file=sys.stderr,
            )
            return 1

    SHARED_DIR.mkdir(parents=True, exist_ok=True)
    PROTO_DIR.mkdir(parents=True, exist_ok=True)
    ECU_DIR.mkdir(parents=True, exist_ok=True)
    # Remove stale ODX outputs so a removed ECU or shared file cannot linger.
    for stale in odx_files():
        stale.unlink()

    shared_path = SHARED_DIR / "MyCummins_SD.odx-d"
    shared_path.write_bytes(build_shared_odx(groups, faults))
    (SHARED_DIR / "MyCummins_FaultElement.odx-d").write_bytes(build_fault_element_odx())
    (PROTO_DIR / "MyCummins_CPS.odx-d").write_bytes(build_comparam_odx())
    (PROTO_DIR / "MyCummins_PR.odx-d").write_bytes(build_protocol_odx(protocols))
    for ecu in ecus:
        ecu_path = ECU_DIR / f"{ecu['short']}.odx-d"
        ecu_path.write_bytes(build_ecu_odx(ecu, set(groups)))

    paths = odx_files()
    errors = validate_odx(paths)
    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        print("ODX validation failed; PDX was not written.", file=sys.stderr)
        if PDX_PATH.exists():
            PDX_PATH.unlink()
        return 1

    try:
        build_pdx(paths)
    except ValueError as exc:
        print(f"PDX catalog validation failed: {exc}", file=sys.stderr)
        if PDX_PATH.exists():
            PDX_PATH.unlink()
        return 1
    print(
        f"Built {len(paths)} ODX-D files ({len(faults)} DTCs across {len(groups)} module groups) "
        f"and {PDX_PATH.name}; validated against {SCHEMA_PATH.name}."
    )
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "command",
        nargs="?",
        choices=("build", "validate"),
        default="build",
        help="build (default) generates ODX + validates + writes PDX; validate checks existing files",
    )
    args = parser.parse_args()
    if args.command == "validate":
        errors = validate_odx(odx_files())
        if errors:
            for err in errors:
                print(err, file=sys.stderr)
            return 1
        print(f"Validated {len(odx_files())} ODX-D files with no errors.")
        return 0
    return build()


if __name__ == "__main__":
    raise SystemExit(main())
