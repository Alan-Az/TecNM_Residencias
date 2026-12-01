#!/usr/bin/env python3
"""Ensaya el esquema nuevo y la migración sin conectarse a bases reales."""
from pathlib import Path
import importlib.util
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
migration = (root / 'docs/database/manual-migrations/20261203_remove_local_password_hash.sql').read_text()
legacy = '''
CREATE TABLE users (id bigint PRIMARY KEY, email text NOT NULL, password_hash text NOT NULL);
CREATE TABLE students (id bigint PRIMARY KEY, user_id bigint REFERENCES users(id), has_social_service boolean NOT NULL);
CREATE TABLE projects (id bigint PRIMARY KEY, student_id bigint REFERENCES students(id));
INSERT INTO users VALUES (1, 'student@example.test', 'old-hash');
INSERT INTO students VALUES (2, 1, true);
INSERT INTO projects VALUES (3, 2);
'''
checks = '''
INSERT INTO users VALUES (4, 'new@example.test');
DO $$ BEGIN
 IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'users' AND column_name = 'password_hash') THEN RAISE EXCEPTION 'La columna permanece'; END IF;
 IF NOT EXISTS (SELECT 1 FROM users u JOIN students s ON s.user_id=u.id JOIN projects p ON p.student_id=s.id WHERE u.id=1 AND s.has_social_service AND p.id=3) THEN RAISE EXCEPTION 'Se perdió una relación'; END IF;
END $$;
'''
fresh_checks = '''
DO $$ BEGIN
 IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'users' AND column_name = 'password_hash') THEN RAISE EXCEPTION 'El esquema nuevo tiene contraseñas'; END IF;
 IF NOT EXISTS (SELECT 1 FROM users WHERE email = 'admin@monclova.tecnm.mx') THEN RAISE EXCEPTION 'Falta el perfil administrador'; END IF;
END $$;
'''

def run(sql):
    with tempfile.TemporaryDirectory(prefix='residencias-password-pg-') as directory:
        data = str(Path(directory) / 'data')
        subprocess.run(['initdb', '-D', data, '-A', 'trust', '--no-instructions'], check=True, capture_output=True, text=True)
        sql = '\n'.join(line for line in sql.splitlines() if line.strip()) + '\n\n'
        result = subprocess.run(['postgres', '--single', '-D', data, '-j', 'postgres'], input=sql, capture_output=True, text=True)
        output = result.stdout + result.stderr
        if result.returncode or 'ERROR:' in output or 'FATAL:' in output:
            raise SystemExit(output)

run(legacy + migration + migration + checks)
spec = importlib.util.spec_from_file_location('student_import', root / 'database/scripts/import_students_from_pdf.py')
importer = importlib.util.module_from_spec(spec)
spec.loader.exec_module(importer)
student = {'control_number': '20689999', 'email': 'student@example.test', 'first_name': 'Ana',
           'last_name_1': 'Prueba', 'last_name_2': None, 'gender': None, 'career_id': 1,
           'gpa': 90.0, 'is_active': True}
import_sql = importer.generate_sql([student])
assert 'password_hash' not in import_sql and 'legacy_sha256' not in import_sql
fresh_checks += "DO $$ BEGIN IF NOT EXISTS (SELECT 1 FROM users WHERE email = 'student@example.test') THEN RAISE EXCEPTION 'Falló la importación'; END IF; END $$;\n"
run((root / 'docs/database/01_schema_and_essential_seeds.sql').read_text() + import_sql + fresh_checks)
print('OK: esquema nuevo y migración repetible conservan perfiles, requisitos y relaciones.')
