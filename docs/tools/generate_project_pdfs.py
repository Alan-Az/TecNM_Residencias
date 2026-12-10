#!/usr/bin/env python3
"""Render the system operation manuals to institutionally branded PDFs."""
from __future__ import annotations

import html
import base64
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs" / "entregables"
LOGO = ROOT / "RTecNM_V2_Frontend" / "src" / "assets" / "images" / "tecnm-logo-white.svg"
AUTHOR = "Alan Azeim Rodríguez Villanueva"
STUDENT_ID = "I23050359"
SCHOOL = "Tecnológico Nacional de México · Campus Monclova"

CSS = r"""
@page { size: A4; margin: 18mm 17mm 20mm; @bottom-left { content: "TecNM · Campus Monclova"; color:#64748B; font:9px Arial,sans-serif; } @bottom-right { content: "Página " counter(page); color:#64748B; font:9px Arial,sans-serif; } }
@page:first { @bottom-left { content: ""; } @bottom-right { content: ""; } }
* { box-sizing: border-box; }
body { margin:0; color:#1E293B; font:10.2pt/1.55 Arial,Helvetica,sans-serif; }
h1,h2,h3,h4 { color:#1B396A; page-break-after:avoid; line-height:1.25; }
h1 { font-size:25pt; border-bottom:3px solid #C5A059; padding-bottom:9px; }
h2 { font-size:17pt; margin-top:25px; padding-bottom:5px; border-bottom:1px solid #D8DEE8; }
h3 { font-size:13pt; margin-top:20px; }
h4 { font-size:11pt; }
p { margin:7px 0 10px; orphans:3; widows:3; }
a { color:#1B396A; text-decoration:none; }
blockquote { margin:12px 0; padding:10px 14px; border-left:4px solid #C5A059; background:#F7F3E9; }
table { border-collapse:collapse; width:100%; margin:12px 0 17px; font-size:8.7pt; page-break-inside:auto; }
thead { display:table-header-group; }
tr { page-break-inside:avoid; }
th { background:#1B396A; color:#fff; text-align:left; }
th,td { padding:7px 8px; border:1px solid #D8DEE8; vertical-align:top; }
tr:nth-child(even) td { background:#F4F6F9; }
code { font:9pt Consolas,"Liberation Mono",monospace; background:#F1F5F9; padding:1px 3px; }
pre { white-space:pre-wrap; background:#F1F5F9; border-left:3px solid #C5A059; padding:10px; page-break-inside:avoid; }
pre code { padding:0; }
ul,ol { padding-left:24px; }
li { margin:4px 0; }
img { max-width:100%; height:auto; }
img[src*="flujo-residencia"] { display:block; width:100%; margin:12px auto; page-break-inside:avoid; }
hr { border:0; border-top:1px solid #CBD5E1; margin:20px 0; }
.cover { height:257mm; position:relative; page-break-after:always; padding:22mm 17mm; color:#fff; background:linear-gradient(155deg,#0F2548 0%,#1B396A 69%,#244B88 100%); overflow:hidden; }
.cover:after { content:""; position:absolute; width:150mm; height:150mm; border:1px solid rgba(197,160,89,.35); border-radius:50%; right:-78mm; bottom:-75mm; box-shadow:0 0 0 16mm rgba(197,160,89,.045),0 0 0 34mm rgba(197,160,89,.035); }
.cover-top { display:flex; justify-content:space-between; align-items:flex-start; gap:16mm; border-bottom:1px solid rgba(255,255,255,.32); padding-bottom:12mm; }
.school { color:#fff; font-size:14pt; font-weight:700; letter-spacing:.2px; max-width:95mm; }
.school small { display:block; color:#DCE5F3; font-size:9pt; font-weight:400; margin-top:5px; }
.logo-box { width:68mm; height:30mm; background:#1B396A; border:1px solid rgba(197,160,89,.75); border-radius:3px; display:flex; align-items:center; justify-content:center; padding:5mm; }
.logo-box img { width:100%; max-height:100%; object-fit:contain; }
.cover-main { position:absolute; top:92mm; left:17mm; right:17mm; z-index:1; }
.kicker { color:#E4C887; text-transform:uppercase; letter-spacing:2.1px; font-size:10pt; font-weight:700; }
.cover h1 { color:#fff; border:0; font-size:31pt; line-height:1.13; max-width:165mm; margin:10mm 0 5mm; }
.cover-subtitle { font-size:14pt; color:#DCE5F3; max-width:145mm; }
.cover-rule { width:34mm; height:3px; background:#C5A059; margin:12mm 0; }
.identity { display:grid; grid-template-columns:1fr 1fr; gap:5mm 12mm; width:150mm; }
.identity div { border-bottom:1px solid rgba(255,255,255,.28); padding:3mm 0; }
.identity b { display:block; color:#E4C887; font-size:8pt; text-transform:uppercase; letter-spacing:1px; margin-bottom:1mm; }
.identity span { color:#fff; font-size:11pt; }
.cover-bottom { position:absolute; left:17mm; right:17mm; bottom:17mm; z-index:1; display:flex; justify-content:space-between; color:#DCE5F3; font-size:8.5pt; border-top:1px solid rgba(255,255,255,.25); padding-top:5mm; }
.doc-body { padding-top:0; }
@media print { .cover { -webkit-print-color-adjust:exact; print-color-adjust:exact; } th,.cover { -webkit-print-color-adjust:exact; print-color-adjust:exact; } }
"""


def markdown_fragment(source: Path, temp: Path) -> str:
    text = source.read_text(encoding="utf-8")
    # The title and purpose appear on the designed cover, so avoid repeating H1.
    text = re.sub(r"\A# [^\n]+\n+", "", text, count=1)
    # Resolve local image references before moving the rendered HTML to a temp folder.
    def image_uri(match: re.Match[str]) -> str:
        alt, link = match.group(1), match.group(2)
        if link.startswith(("http://", "https://", "data:")):
            return match.group(0)
        path = (source.parent / link.split("#", 1)[0]).resolve()
        mime = "image/png" if path.suffix.lower() == ".png" else "image/svg+xml"
        data = base64.b64encode(path.read_bytes()).decode("ascii")
        return f'<p><img src="data:{mime};base64,{data}" width="620" alt="{html.escape(alt)}" /></p>'
    text = re.sub(r"!\[([^\]]*)\]\(([^)]+)\)", image_uri, text)
    md_path = temp / f"{source.stem}.md"
    md_path.write_text(text, encoding="utf-8")
    result = subprocess.run(
        ["npm", "exec", "--yes", "--package=marked", "--", "marked", "--gfm", str(md_path)],
        cwd=ROOT, check=True, text=True, capture_output=True,
    )
    return result.stdout


def create_cover(title: str, subtitle: str, svg_path: Path) -> None:
    import base64
    logo = base64.b64encode(LOGO.read_bytes()).decode("ascii")
    title_lines = "".join(
        f'<text x="86" y="{410 + i*57}" class="title">{html.escape(line)}</text>'
        for i, line in enumerate(title.split("\n"))
    )
    subtitle_lines = "".join(
        f'<text x="88" y="{550 + i*31}" class="subtitle">{html.escape(line)}</text>'
        for i, line in enumerate(subtitle.split("\n"))
    )
    svg_path.write_text(f'''<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="794" height="1123" viewBox="0 0 794 1123">
    <defs><linearGradient id="bg" x2="0.9" y2="1"><stop stop-color="#0F2548"/><stop offset="1" stop-color="#244B88"/></linearGradient>
    <style>.school{{font:700 23px Arial,sans-serif;fill:white}}.small{{font:16px Arial,sans-serif;fill:#DCE5F3}}.kicker{{font:700 16px Arial,sans-serif;fill:#E4C887;letter-spacing:2px}}.title{{font:700 40px Arial,sans-serif;fill:white}}.subtitle{{font:20px Arial,sans-serif;fill:#DCE5F3}}.label{{font:700 13px Arial,sans-serif;fill:#E4C887;letter-spacing:1.2px}}.value{{font:18px Arial,sans-serif;fill:white}}.footer{{font:14px Arial,sans-serif;fill:#DCE5F3}}</style></defs>
    <rect width="794" height="1123" fill="url(#bg)"/><circle cx="760" cy="940" r="245" fill="none" stroke="#C5A059" stroke-opacity=".32" stroke-width="2"/><circle cx="760" cy="940" r="205" fill="none" stroke="#C5A059" stroke-opacity=".16" stroke-width="20"/>
    <text x="70" y="86" class="school">Tecnológico Nacional de México</text><text x="70" y="119" class="small">Campus Monclova · Residencias Profesionales</text>
    <rect x="505" y="48" width="226" height="100" rx="4" fill="#1B396A" stroke="#C5A059" stroke-width="2"/><image x="525" y="78" width="186" height="42" preserveAspectRatio="xMidYMid meet" xlink:href="data:image/svg+xml;base64,{logo}"/>
    <line x1="70" y1="178" x2="724" y2="178" stroke="#FFFFFF" stroke-opacity=".35"/><text x="86" y="327" class="kicker">DESARROLLO Y OPERACIÓN · 7.º SEMESTRE</text>
    {title_lines}{subtitle_lines}<rect x="88" y="628" width="105" height="4" fill="#C5A059"/>
    <text x="88" y="697" class="label">RESPONSABLE DE DESARROLLO</text><text x="88" y="728" class="value">{html.escape(AUTHOR)}</text>
    <text x="88" y="790" class="label">MATRÍCULA</text><text x="88" y="821" class="value">{STUDENT_ID}</text>
    <text x="408" y="790" class="label">SEMESTRE</text><text x="408" y="821" class="value">7.º semestre</text>
    <text x="88" y="885" class="label">INSTITUCIÓN</text><text x="88" y="916" class="value">TecNM · Campus Monclova</text>
    <line x1="70" y1="1035" x2="724" y2="1035" stroke="#FFFFFF" stroke-opacity=".3"/><text x="70" y="1070" class="footer">TecNM · Campus Monclova · Residencias Profesionales</text>
    </svg>''', encoding="utf-8")


def render(source: Path, title: str, subtitle: str, destination: Path, temp: Path) -> None:
    fragment = markdown_fragment(source, temp)
    html_doc = f"""<!doctype html><html lang="es"><head><meta charset="utf-8"><title>{html.escape(title)}</title>
    <style>{CSS}</style></head><body><main class="doc-body">{fragment}</main></body></html>"""
    html_path = temp / f"{source.stem}.html"
    html_path.write_text(html_doc, encoding="utf-8")
    office = shutil.which("libreoffice")
    if not office:
        raise RuntimeError("No encontré LibreOffice para exportar el PDF.")
    profile = temp / f"lo-profile-{source.stem}"
    subprocess.run([
        office, "--headless", f"-env:UserInstallation={profile.as_uri()}",
        "--convert-to", "pdf:writer_web_pdf_Export", "--outdir", str(temp), str(html_path),
    ], check=True, capture_output=True, text=True)
    body_pdf = temp / f"{source.stem}.pdf"
    if not body_pdf.exists():
        raise RuntimeError(f"LibreOffice no generó el PDF de {source.name}.")
    cover_svg = temp / f"{source.stem}-cover.svg"
    cover_pdf = temp / f"{source.stem}-cover.pdf"
    create_cover(title, subtitle, cover_svg)
    subprocess.run(["rsvg-convert", "-f", "pdf", "-o", str(cover_pdf), str(cover_svg)], check=True, capture_output=True)
    subprocess.run(["pdfunite", str(cover_pdf), str(body_pdf), str(destination)], check=True, capture_output=True)
    print(f"Generado: {destination.relative_to(ROOT)} ({destination.stat().st_size:,} bytes)")


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    jobs = [
        (ROOT / "docs/sistema-residencias.md", "Sistema de Residencias\nProfesionales", "Arquitectura, funcionamiento y operación\ndel sistema", OUT / "Sistema_Residencias_Profesionales_Alan_Azeim_Rodriguez_Villanueva.pdf"),
        (ROOT / "docs/database/backup-incremental-postgresql19.md", "Procedimiento de\nrecuperación", "Respaldos completos, incrementales y archivos\nadjuntos · PostgreSQL 19", OUT / "Procedimiento_Recuperacion_PostgreSQL19_Alan_Azeim.pdf"),
        (ROOT / "docs/process/proceso-residencia.md", "Proceso de residencia\nprofesional", "Modelo BPMN · roles, decisiones, correcciones\ny cierre", OUT / "Proceso_BPMN_Residencia_Profesional_Alan_Azeim.pdf"),
        (ROOT / "docs/api/logincontrol-integracion.md", "Identidad institucional\nfederada", "Integración de Residencias con\nTecNM_LoginControl", OUT / "Integracion_LoginControl_Alan_Azeim.pdf"),
        (ROOT / "docs/database/modelo-normalizado-3fn.md", "Modelo de datos\nnormalizado", "Dependencias funcionales y diseño\nen tercera forma normal", OUT / "Modelo_Datos_3FN_Alan_Azeim.pdf"),
        (ROOT / "docs/performance/prueba-carga-100-usuarios.md", "Prueba de carga\ndel sistema", "Validación de servicio con 100 usuarios\nsimultáneos", OUT / "Prueba_Carga_100_Usuarios_Alan_Azeim.pdf"),
    ]
    with tempfile.TemporaryDirectory(prefix="tecnm-pdf-render-") as work:
        temp = Path(work)
        for source, title, subtitle, destination in jobs:
            render(source, title, subtitle, destination, temp)


if __name__ == "__main__":
    main()
