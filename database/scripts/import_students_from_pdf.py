#!/usr/bin/env python3
"""
Extrae estudiantes desde un PDF (formato Directorio de Estudiantes Residentes TecNM)
usando `pdftotext -layout` y genera un script SQL idempotente (y/o lo ejecuta en PostgreSQL).
"""

import argparse
import hashlib
import re
import subprocess
import sys
from pathlib import Path

CONTROL_RE = re.compile(r"^([A-Z]?\d{2}[A-Z0-9]{4,9})\s+(.+)$")


def parse_pdf_lines(pdf_path: str) -> list[dict]:
    result = subprocess.run(
        ["pdftotext", "-layout", pdf_path, "-"],
        capture_output=True,
        text=True,
        check=True,
    )
    lines = result.stdout.splitlines()

    records: list[dict] = []
    current: list[str] | None = None

    for raw in lines:
        stripped = raw.strip()
        if not stripped:
            continue
        if (
            stripped.startswith("Directorio de Estudiantes")
            or stripped.startswith("No. Control")
            or "TecNM Campus Monclova - Sistema de Residencias" in stripped
            or stripped.startswith("\x0c")
        ):
            # Flush on page footer/header
            if current:
                records.append(parse_block(current))
                current = None
            continue

        # Clean form-feed if attached
        clean_raw = raw.lstrip("\x0c")
        if CONTROL_RE.match(clean_raw.strip()):
            if current:
                records.append(parse_block(current))
            current = [clean_raw]
        elif current is not None:
            current.append(clean_raw)

    if current:
        records.append(parse_block(current))

    return [r for r in records if r is not None]


def split_name_parts(full_name: str) -> tuple[str, str, str | None]:
    parts = [p for p in full_name.split() if p]
    if len(parts) == 0:
        return ("Estudiante", "TecNM", None)
    if len(parts) == 1:
        return (parts[0], "TecNM", None)
    if len(parts) == 2:
        return (parts[0], parts[1], None)
    if len(parts) == 3:
        return (parts[0], parts[1], parts[2])
    # 4+ palabras: últimas 2 son apellidos, el resto nombre(s)
    return (" ".join(parts[:-2]), parts[-2], parts[-1])


def parse_block(block_lines: list[str]) -> dict | None:
    first_line = block_lines[0]
    m = re.match(
        r"^\s*([A-Z]?\d{2}[A-Z0-9]{4,9})\s+(.+?)\s+(Masculino|Femenino|—|-)\s+(\S+)\s+(\d+)\s+([0-9.]+)\s+(Ac\s*vo|Activo|Inac\s*vo|Inactivo)\s+(\d{2}/\d{2}/\d{4})\s+(\d{2}/\d{2}/\d{4})\s*$",
        first_line,
    )
    if not m:
        return None

    control_number = m.group(1).strip()
    name_parts = [m.group(2).strip()]
    gender_raw = m.group(3).strip()
    email_parts = [m.group(4).strip()]
    career_id = int(m.group(5))
    gpa = float(m.group(6))
    status_raw = m.group(7).replace(" ", "").lower()
    is_active = status_raw.startswith("ac")

    # Continuación de nombre y/o correo en líneas siguientes
    for cont in block_lines[1:]:
        # Detectar columnas por posición aproximada (correo empieza alrededor de col 40-55)
        stripped = cont.strip()
        if not stripped:
            continue
        # Si contiene caracteres típicos de continuación de email (@, .tecnm, a.tecnm.mx, etc.)
        tokens = re.split(r"\s{2,}", stripped)
        if len(tokens) >= 2:
            name_parts.append(tokens[0].strip())
            email_parts.append(tokens[1].strip())
        else:
            tok = tokens[0].strip()
            if "@" in tok or ".mx" in tok or ".tecnm" in tok or tok.startswith("a.tecnm"):
                email_parts.append(tok)
            else:
                name_parts.append(tok)

    full_name = " ".join(p for p in name_parts if p)
    email = "".join(p for p in email_parts if p).lower()
    first_name, last_name_1, last_name_2 = split_name_parts(full_name)

    gender = None
    if gender_raw in ("Masculino", "Femenino"):
        gender = gender_raw

    return {
        "control_number": control_number,
        "first_name": first_name,
        "last_name_1": last_name_1,
        "last_name_2": last_name_2,
        "gender": gender,
        "email": email,
        "career_id": career_id,
        "gpa": gpa,
        "is_active": is_active,
    }


def sql_str(val: str | None) -> str:
    if val is None:
        return "NULL"
    return "'" + val.replace("'", "''") + "'"


def generate_sql(students: list[dict]) -> str:
    lines = [
        "-- Generado automáticamente desde PDF de estudiantes TecNM",
        "BEGIN;",
        "",
    ]

    for s in students:
        ctrl = sql_str(s["control_number"])
        legacy_hash = "$legacy_sha256$" + hashlib.sha256(s["control_number"].encode("utf-8")).hexdigest().lower()
        pw_hash = sql_str(legacy_hash)
        email = sql_str(s["email"])
        fn = sql_str(s["first_name"])
        ln1 = sql_str(s["last_name_1"])
        ln2 = sql_str(s["last_name_2"])
        gender = sql_str(s["gender"])
        career_id = s["career_id"]
        gpa = f"{s['gpa']:.2f}"
        active = "TRUE" if s["is_active"] else "FALSE"

        lines.append(
            f"""
DO $$
DECLARE
    v_user_id BIGINT;
    v_student_role_id BIGINT;
BEGIN
    SELECT id INTO v_user_id FROM users WHERE LOWER(email) = LOWER({email}) LIMIT 1;
    IF v_user_id IS NULL THEN
        INSERT INTO users (
            email, password_hash, role, is_admin, is_active, is_visible,
            first_name, last_name, last_name_2, control_number, career_id
        ) VALUES (
            {email}, {pw_hash}, 'student', FALSE, {active}, TRUE,
            {fn}, {ln1}, {ln2}, {ctrl}, {career_id}
        )
        RETURNING id INTO v_user_id;
    END IF;

    SELECT id INTO v_student_role_id FROM roles WHERE code = 'student' LIMIT 1;
    IF v_student_role_id IS NOT NULL THEN
        INSERT INTO user_roles (user_id, role_id, is_active)
        VALUES (v_user_id, v_student_role_id, TRUE)
        ON CONFLICT (user_id, role_id) DO NOTHING;
    END IF;

    INSERT INTO students (
        user_id, control_number, first_name, last_name_1, last_name_2,
        gender, career_id, gpa, is_active, is_visible
    ) VALUES (
        v_user_id, {ctrl}, {fn}, {ln1}, {ln2},
        {gender}, {career_id}, {gpa}, {active}, TRUE
    )
    ON CONFLICT (control_number) DO UPDATE SET
        first_name = EXCLUDED.first_name,
        last_name_1 = EXCLUDED.last_name_1,
        last_name_2 = EXCLUDED.last_name_2,
        gender = COALESCE(EXCLUDED.gender, students.gender),
        career_id = EXCLUDED.career_id,
        gpa = EXCLUDED.gpa,
        is_active = EXCLUDED.is_active,
        updated_at = NOW();
END $$;"""
        )

    lines.append("\nCOMMIT;")
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description="Importar estudiantes desde PDF a PostgreSQL")
    parser.add_argument("pdf_path", help="Ruta al archivo PDF")
    parser.add_argument("--out-sql", default="/tmp/import_students.sql", help="Archivo SQL de salida")
    parser.add_argument("--dry-run", action="store_true", help="Solo parsear y mostrar resumen sin ejecutar SQL")
    args = parser.parse_args()

    students = parse_pdf_lines(args.pdf_path)
    print(f"Total estudiantes parseados: {len(students)}")
    if not students:
        print("No se encontraron registros válidos en el PDF.", file=sys.stderr)
        return 1

    print("Primeros 3:")
    for s in students[:3]:
        print(" ", s)
    print("Últimos 3:")
    for s in students[-3:]:
        print(" ", s)

    sql_content = generate_sql(students)
    Path(args.out_sql).write_text(sql_content, encoding="utf-8")
    print(f"SQL generado en: {args.out_sql}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
