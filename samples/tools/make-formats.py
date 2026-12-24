"""Writes the sample documents of other kinds: a two-page PDF data sheet and a Visio drawing (stdlib only).

The files hold only invented content for the fictitious Orchid control unit of the technical-build-notes sample: drawn
rectangles and text in the standard PDF fonts. They are written the same way every time (fixed zip times), so the
checked-in copies can be compared with a fresh run.
"""
import os
import zipfile

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
images = os.path.join(root, "technical-build-notes", "images")


def pdf_text(x, y, size, text, font="F1"):
    escaped = text.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
    return f"BT /{font} {size} Tf {x} {y} Td ({escaped}) Tj ET\n"


def pdf_rect(x, y, w, h, fill=None, stroke=None):
    out = ""
    if fill:
        out += f"{fill[0]} {fill[1]} {fill[2]} rg {x} {y} {w} {h} re f\n"
    if stroke:
        out += f"{stroke[0]} {stroke[1]} {stroke[2]} RG 0.75 w {x} {y} {w} {h} re S\n"
    return out


def datasheet():
    width, height = 360, 215
    first = pdf_rect(0, 0, width, height, fill=(0.97, 0.97, 0.95))
    first += pdf_rect(0, height - 60, width, 60, fill=(0.2, 0.25, 0.35))
    first += "1 1 1 rg\n" + pdf_text(20, height - 28, 20, "Orchid Control Unit", "F2")
    first += "0.85 0.88 0.95 rg\n" + pdf_text(20, height - 48, 11, "Data sheet OCU-DS-0042, revision C")
    first += "0.1 0.1 0.1 rg\n"
    for i, line in enumerate([
        "Supply: 24 V DC, 12 W maximum",
        "Flash: 1024 KiB, RAM: 256 KiB",
        "Temperature: -40 to 85 degrees C (extended board)",
        "Service connector: see page 2",
    ]):
        first += pdf_text(20, height - 95 - i * 22, 11, line)

    second = pdf_rect(0, 0, width, height, fill=(1, 1, 1))
    second += "0.1 0.1 0.1 rg\n" + pdf_text(20, height - 28, 15, "Service connector pins", "F2")
    pins = [("1", "24 V supply"), ("2", "Ground"), ("3", "Serial transmit"), ("4", "Serial receive"), ("5", "Reset")]
    for i, (pin, label) in enumerate(pins):
        y = height - 70 - i * 32
        second += pdf_rect(20, y, 40, 24, fill=(0.2, 0.25, 0.35))
        second += "1 1 1 rg\n" + pdf_text(37, y + 8, 11, pin, "F2")
        second += pdf_rect(60, y, 220, 24, fill=(0.93, 0.95, 0.98), stroke=(0.2, 0.25, 0.35))
        second += "0.1 0.1 0.1 rg\n" + pdf_text(70, y + 8, 11, label)

    objects = [
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [3 0 R 5 0 R] /Count 2 >>",
        f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {width} {height}] /Contents 4 0 R "
        "/Resources << /Font << /F1 7 0 R /F2 8 0 R >> >> >>",
        stream(first),
        f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {width} {height}] /Contents 6 0 R "
        "/Resources << /Font << /F1 7 0 R /F2 8 0 R >> >> >>",
        stream(second),
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
    ]
    out = "%PDF-1.4\n"
    offsets = []
    for number, body in enumerate(objects, 1):
        offsets.append(len(out))
        out += f"{number} 0 obj\n{body}\nendobj\n"
    xref = len(out)
    out += f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n"
    out += "".join(f"{offset:010d} 00000 n \n" for offset in offsets)
    out += f"trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"
    return out.encode("latin-1")


def stream(content):
    return f"<< /Length {len(content)} >>\nstream\n{content}endstream"


def box(shape_id, x, y, w, h, fill, line, text):
    return f"""    <Shape ID="{shape_id}" Type="Shape">
      <Cell N="PinX" V="{x}"/><Cell N="PinY" V="{y}"/><Cell N="Width" V="{w}"/><Cell N="Height" V="{h}"/>
      <Cell N="LocPinX" V="0"/><Cell N="LocPinY" V="0"/><Cell N="Angle" V="0"/>
      <Cell N="FillForegnd" V="{fill}"/><Cell N="FillPattern" V="1"/>
      <Cell N="LineColor" V="{line}"/><Cell N="LineWeight" V="0.03"/><Cell N="LinePattern" V="1"/>
      <Section N="Character"><Row IX="0"><Cell N="Color" V="#FFFFFF"/><Cell N="Size" V="0.16"/><Cell N="Style" V="1"/></Row></Section>
      <Section N="Paragraph"><Row IX="0"><Cell N="HorzAlign" V="1"/></Row></Section>
      <Section N="Geometry" IX="0">
        <Row T="MoveTo" IX="1"><Cell N="X" V="0"/><Cell N="Y" V="0"/></Row>
        <Row T="LineTo" IX="2"><Cell N="X" V="{w}"/><Cell N="Y" V="0"/></Row>
        <Row T="LineTo" IX="3"><Cell N="X" V="{w}"/><Cell N="Y" V="{h}"/></Row>
        <Row T="LineTo" IX="4"><Cell N="X" V="0"/><Cell N="Y" V="{h}"/></Row>
        <Row T="LineTo" IX="5"><Cell N="X" V="0"/><Cell N="Y" V="0"/></Row>
      </Section>
      <Text>{text}</Text>
    </Shape>
"""


def arrow(shape_id, x1, y, x2):
    return f"""    <Shape ID="{shape_id}" Type="Shape">
      <Cell N="PinX" V="{x1}"/><Cell N="PinY" V="{y}"/><Cell N="Width" V="{x2 - x1}"/><Cell N="Height" V="0"/>
      <Cell N="LocPinX" V="0"/><Cell N="LocPinY" V="0"/><Cell N="Angle" V="0"/>
      <Cell N="BeginX" V="{x1}"/><Cell N="BeginY" V="{y}"/><Cell N="EndX" V="{x2}"/><Cell N="EndY" V="{y}"/>
      <Cell N="LineColor" V="#334155"/><Cell N="LineWeight" V="0.03"/><Cell N="LinePattern" V="1"/>
      <Cell N="EndArrow" V="4"/><Cell N="EndArrowSize" V="2"/>
      <Section N="Geometry" IX="0">
        <Cell N="NoFill" V="1"/>
        <Row T="MoveTo" IX="1"><Cell N="X" V="0"/><Cell N="Y" V="0"/></Row>
        <Row T="LineTo" IX="2"><Cell N="X" V="{x2 - x1}"/><Cell N="Y" V="0"/></Row>
      </Section>
    </Shape>
"""


def boot_sequence():
    namespaces = ('xmlns="http://schemas.microsoft.com/office/visio/2012/main" '
                  'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"')
    relationships = "http://schemas.openxmlformats.org/package/2006/relationships"
    visio = "http://schemas.microsoft.com/visio/2010/relationships"
    steps = [("Power on", "#2563EB", "#1E3A8A"), ("Bootloader", "#7C3AED", "#4C1D95"),
             ("Verify image", "#DB2777", "#831843"), ("Main image", "#059669", "#064E3B")]
    shapes = ""
    for index, (label, fill, line) in enumerate(steps):
        shapes += box(index + 1, 0.2 + index * 1.7, 0.4, 1.3, 0.7, fill, line, label)
    for index in range(len(steps) - 1):
        shapes += arrow(10 + index, 1.5 + index * 1.7, 0.75, 1.9 + index * 1.7)
    page = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n<PageContents {namespaces}>\n  <Shapes>\n'
            f'{shapes}  </Shapes>\n</PageContents>\n')
    parts = [
        ("[Content_Types].xml",
         '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n'
         '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">\n'
         '  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml" />\n'
         '  <Default Extension="xml" ContentType="application/xml" />\n</Types>\n'),
        ("_rels/.rels",
         f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n<Relationships xmlns="{relationships}">\n'
         f'  <Relationship Id="rId1" Type="{visio}/document" Target="visio/document.xml" />\n</Relationships>\n'),
        ("visio/document.xml", f"<VisioDocument {namespaces}></VisioDocument>\n"),
        ("visio/_rels/document.xml.rels",
         f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n<Relationships xmlns="{relationships}">\n'
         f'  <Relationship Id="rId1" Type="{visio}/pages" Target="pages/pages.xml" />\n</Relationships>\n'),
        ("visio/pages/pages.xml",
         f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n<Pages {namespaces}>\n'
         '  <Page ID="0" Name="Boot" NameU="Boot">\n'
         '    <PageSheet><Cell N="PageWidth" V="7"/><Cell N="PageHeight" V="1.3"/></PageSheet>\n'
         '    <Rel r:id="rId1"/>\n  </Page>\n</Pages>\n'),
        ("visio/pages/_rels/pages.xml.rels",
         f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n<Relationships xmlns="{relationships}">\n'
         f'  <Relationship Id="rId1" Type="{visio}/page" Target="page1.xml" />\n</Relationships>\n'),
        ("visio/pages/page1.xml", page),
    ]
    return write_zip(parts)


def write_zip(parts):
    import io
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as archive:
        for name, text in parts:
            info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(info, text.encode("utf-8"))
    return buffer.getvalue()


os.makedirs(images, exist_ok=True)
with open(os.path.join(images, "ocu-sheet.pdf"), "wb") as file:
    file.write(datasheet())
with open(os.path.join(images, "boot-sequence.vsdx"), "wb") as file:
    file.write(boot_sequence())
