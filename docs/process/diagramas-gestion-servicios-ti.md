# Diagramas — Fundamentos de Gestión de Servicios de TI (IFE-1014)

Colección de diagramas específicos del **Sistema de Residencias Profesionales (`TecNM_Residencias`)** alineados con [DOC_1_FUNDAMENTOS_GESTION_SERVICIOS_TI.md](../DOC_1_FUNDAMENTOS_GESTION_SERVICIOS_TI.md), [service-catalog-sla-bpmn.md](../operations/service-catalog-sla-bpmn.md), [proyecto-integrador-cumplimiento.md](../operations/proyecto-integrador-cumplimiento.md) y los controladores/estados reales del backend.

---

## 1. Proceso de Negocio (BPMN con 5 Carriles, 5 Compuertas y 7 Excepciones)

```mermaid
flowchart TB
    subgraph L1["Carril 1: Estudiante"]
        E_Start(["Inicio: Acceso al portal<br/>https://residencias.tecnm-monclova.local"])
        E_Capture["Capturar anteproyecto y empresa<br/>POST /api/v1/projects<br/>Subir Solicitud/Anteproyecto<br/>POST /api/v1/documents"]
        E_Submit["Enviar a revisión<br/>PATCH /api/v1/projects/{id}/submit"]
        E_FixProp["Atender observaciones y reenviar<br/>PUT /api/v1/projects/{id}"]
        E_Exec["Registrar actividades 26 semanas y avances<br/>POST /api/v1/projects/{projectId}/activities<br/>POST /api/v1/projects/{projectId}/activities/progress"]
        E_CloseDocs["Subir documentos de cierre<br/>formato_29, formato_29v2, formato_30,<br/>carta_terminacion, proyecto_final"]
        E_FixDocs["Reemplazar documentos observados<br/>POST /api/v1/documents"]
        E_EndOk(["Fin: Expediente liberado<br/>y consultable 24x7"])
    end

    subgraph L2["Carril 2: TecNM_LoginControl"]
        LC_Auth["Autenticar identidad institucional<br/>y verificar asignación al módulo"]
        LC_Code["Emitir ticket + código temporal<br/>con correlación state"]
    end

    subgraph L3["Carril 3: Sistema de Residencias (.NET 10 + PostgreSQL 19)"]
        S_Callback["Validar state, canjear código y vincular<br/>login_control_user_id<br/>GET /api/v1/auth/central/callback<br/>POST /api/v1/auth/central/complete"]
        G1{"Compuerta 1:<br/>¿Sesión institucional<br/>autorizada?"}
        S_SyncReq["Sincronizar requisitos B2B (timeout 5s)<br/>Servicio Social / Complementarias / Escolar<br/>POST /api/v1/students/{id}/sync-requirements"]
        G2{"Compuerta 2:<br/>¿Datos y archivos<br/>válidos (≤15 MB)?"}
        S_SaveProp["Persistir en projects/documents (under_review)<br/>+ audit_logs (AuditSessionInterceptor)<br/>+ SignalR NotificationsChanged"]
        S_FailSave["Excepción 7: Falla técnica al guardar<br/>Rollback transaccional, sin emitir aviso"]
        S_SaveTrack["Persistir avances/evaluaciones<br/>y notificar vía /hubs/notifications"]
        S_Close["Registrar liberación/cierre<br/>Status: completed + libranza<br/>+ audit_logs"]
    end

    subgraph L4["Carril 4: Asesor / Jefatura de Carrera"]
        A_Review["Revisar anteproyecto y dictaminar<br/>PATCH /api/v1/projects/{id}/status"]
        G3{"Compuerta 3:<br/>¿Resultado<br/>académico?"}
        A_EndRej(["Fin: Rechazo definitivo<br/>Status: rejected + motivo"])
        A_Follow["Validar avances, registrar asesorías<br/>y calificaciones parciales/finales<br/>POST /api/v1/evaluations/sessions<br/>POST /api/v1/evaluations"]
        G4{"Compuerta 4:<br/>¿Avance suficiente<br/>para cierre?"}
    end

    subgraph L5["Carril 5: Vinculación"]
        V_Review["Verificar integridad documental final<br/>GET /api/v1/documents/project/{id}/missing-checklist<br/>PATCH /api/v1/documents/{id}/status"]
        G5{"Compuerta 5:<br/>¿Documentación final<br/>completa y válida?"}
    end

    E_Start --> LC_Auth --> LC_Code --> S_Callback --> G1
    G1 -- "No (Excepción 1: Sesión vencida/revocada)" --> LC_Auth
    G1 -- "Sí" --> S_SyncReq --> E_Capture --> E_Submit --> G2
    G2 -- "No (Excepción 2: Datos/archivo inválidos)" --> E_Capture
    G2 -- "Sí" --> S_SaveProp
    S_SaveProp -. "Error BD/disco" .-> S_FailSave
    S_SaveProp --> A_Review --> G3
    G3 -- "Ajustes (Excepción 3: draft)" --> E_FixProp --> E_Submit
    G3 -- "Rechazo definitivo" --> A_EndRej
    G3 -- "Aprobado (approved / in_progress)" --> E_Exec --> A_Follow --> G4
    G4 -- "No (Excepción 4: Evidencia insuficiente)" --> E_Exec
    G4 -- "Sí" --> E_CloseDocs --> S_SaveTrack --> V_Review --> G5
    G5 -- "No (Excepción 5: Doc rechazado)" --> E_FixDocs --> V_Review
    G5 -- "Sí" --> S_Close --> E_EndOk
```

---

## 2. Secuencia: Autenticación Federada, Trámite Transaccional, Auditoría y SignalR

```mermaid
sequenceDiagram
    autonumber
    actor U as Usuario (Estudiante / Asesor / Vinculación)
    participant SPA as Frontend Vue 3 (Pinia + Axios)
    participant NX as Nginx Proxy (:8443 TLSv1.2/1.3)
    participant LC as TecNM_LoginControl (IdP)
    participant API as Backend .NET 10 (backend_pool)
    participant DB as PostgreSQL 19 (Primario + audit_logs)
    participant HUB as SignalR /hubs/notifications

    Note over U,LC: Etapa 1: Autenticación Federada y Sesión Central
    U->>SPA: Accede al portal
    SPA->>LC: Redirección OAuth/Ticket con state
    LC-->>SPA: Callback con code + state
    SPA->>NX: GET /api/v1/auth/central/callback
    NX->>API: Proxy pass a backend_pool
    API->>LC: Validar ticket / certificado (SHA-256 pinning)
    LC-->>API: Identidad federada (login_control_user_id, email, roles)
    SPA->>API: POST /api/v1/auth/central/complete
    API-->>SPA: JWT Bearer (ClockSkew = 0) + perfil

    Note over SPA,HUB: Etapa 2: Conexión Segura SignalR (Excepción 6: Fallback polling 5 min)
    SPA->>NX: WS /hubs/notifications/negotiate?access_token=JWT
    Note right of NX: access_log off en /hubs/ para no exponer JWT
    NX->>HUB: CentralSessionValidator valida vigencia en LoginControl
    HUB-->>SPA: Conexión WebSocket establecida

    Note over U,DB: Etapa 3: Operación Transaccional + Auditoría Inmutable
    U->>SPA: Envía anteproyecto / dictamen / documento
    SPA->>NX: PATCH /api/v1/projects/{id}/submit (o /status)
    NX->>API: Forward con X-Real-IP, X-Forwarded-For y Bearer JWT
    API->>DB: BEGIN TRANSACTION
    API->>DB: SELECT set_config('app.current_user_id', @userId, true)
    API->>DB: UPDATE projects / INSERT documents
    DB->>DB: fn_audit_trigger() inserta en audit_logs (partición mensual UTC, secretos redactados)
    API->>DB: INSERT notification (persistencia previa obligatoria)
    DB-->>API: COMMIT OK

    Note over API,SPA: Etapa 4: Aviso en Tiempo Real sin Datos Sensibles
    API->>HUB: Emitir evento NotificationsChanged (sin payload del expediente)
    HUB-->>SPA: NotificationsChanged
    SPA->>NX: GET /api/v1/notifications/pending
    NX->>API: Filtrar por usuario, rol, carrera y modalidad
    API-->>SPA: Lista autorizada de avisos pendientes
```

---

## 3. Máquina de Estados: Ciclo de Vida del Proyecto y Documentos

### 3A. Ciclo de Vida del Proyecto (`ProjectStatus`)

```mermaid
stateDiagram-v2
    direction TB

    [*] --> draft : Crear borrador
    [*] --> pending : POST /api/v1/projects

    draft --> proposed : PATCH /submit
    pending --> under_review : POST /accreditation
    proposed --> under_review : Turnar a revisión

    under_review --> draft : Observaciones (/status o /reset-to-draft)
    under_review --> rejected : PATCH /status (Rechazo definitivo)
    under_review --> approved : PATCH /status (Aprobado)

    approved --> in_progress : Inicio de actividades (26 semanas)
    in_progress --> completed : Cierre documental (F-29v2, F-30, Terminación, Libranza)

    draft --> cancelled : PATCH /cancel
    pending --> cancelled : PATCH /cancel
    proposed --> cancelled : PATCH /cancel

    completed --> [*]
    rejected --> [*]
    cancelled --> [*]
```

### 3B. Ciclo de Vida Documental (`DocumentStatus`)

```mermaid
stateDiagram-v2
    direction LR

    [*] --> uploaded : POST /api/v1/documents (Estudiante)
    [*] --> approved : POST /api/v1/documents (Asesor)

    uploaded --> under_review : En revisión
    uploaded --> approved : PATCH /status (approved)
    uploaded --> rejected : PATCH /status (rejected)

    under_review --> approved : Validado
    under_review --> rejected : Observado (RejectionReason)

    rejected --> uploaded : Reemplazo del estudiante
    approved --> [*]
```

---

## 4. Arquitectura del Servicio de TI, SLAs y Continuidad (HA + DR)

```mermaid
flowchart LR
    subgraph EXT["Clientes y Dependencias Externas"]
        CLI["Navegadores Web (6 Roles)<br/>24x7 Autoservicio"]
        SONDA["Monitoreo / Medición<br/>measure-http.py & monitor-resources.py"]
        IDP["TecNM_LoginControl<br/>(Identidad Federada)"]
        B2B["ExternalModules B2B (Timeout 5s)<br/>Servicio Social · Complementarias · Escolar"]
        SMTP["Servidor SMTP Institucional<br/>(Notificaciones correo)"]
    end

    subgraph PUB["Red Docker: tecnm_public"]
        NGX["Nginx Reverse Proxy<br/>:8080 -> 301 -> :8443 TLSv1.2/1.3<br/>Cabeceras HSTS/CSP · SLA ≤ 2s extremo a extremo"]
        FE["Frontend SPA (Vue 3)<br/>Estáticos Nginx"]
        BE1["backend (.NET 10 :5185)<br/>Health: /api/v1/health"]
        BE2["backend-2 (.NET 10 :5185)<br/>upstream backend_pool (Rolling Update HA)"]
    end

    subgraph INT["Red Docker: tecnm_internal (internal: true — Sin acceso externo)"]
        PGM[("PostgreSQL 19 Primario<br/>AppDbContext (Escrituras + audit_logs)<br/>wal_level=replica")]
        PGR[("PostgreSQL 19 Réplica<br/>AppReadDbContext (NoTracking: Reportes/KPIs)")]
        VOL_UP[("/app/uploads<br/>Expedientes PDF")]
        VOL_BK[("/app/backups<br/>backup-db.sh · backup-incremental.sh<br/>attachments-backup.py · RPO ≤ 24h")]
    end

    CLI -- "HTTPS :8443" --> NGX
    SONDA -- "SLA Disponibilidad ≥ 99%<br/>SLA Latencia ≤ 2s" --> NGX
    NGX -- "/ (SPA)" --> FE
    NGX -- "/api/* & /hubs/*<br/>proxy_next_upstream" --> BE1
    NGX -- "Failover / Balanceo" --> BE2

    BE1 & BE2 -- "Validación sesión + SHA-256" --> IDP
    BE1 & BE2 -- "sync-requirements" --> B2B
    BE1 & BE2 -- "EmailBackgroundWorker" --> SMTP

    BE1 & BE2 -- "Escritura transaccional" --> PGM
    BE1 & BE2 -- "Lectura analítica" --> PGR
    PGM -- "Streaming WAL (scram-sha-256)" --> PGR
    BE1 & BE2 --> VOL_UP
    PGM & VOL_UP -. "Respaldo + Simulacro DR<br/>RTO meta: 4h (propuesta ≤15m, medido 5.30s)" .-> VOL_BK
```

---

## 5. Gestión de Incidentes (6 Etapas) y Cambios sin Interrupción (8 Pasos)

```mermaid
flowchart TB
    subgraph INC["Gestión de Incidentes y Solicitudes (6 Etapas)"]
        I1["1. Registro<br/>Folio único, solicitante, servicio,<br/>evidencia saneada (sin tokens/contraseñas)"]
        I2{"2. Clasificación<br/>y Prioridad"}
        P1["P1 Crítica: Indisponibilidad total / seguridad<br/>Acuse ≤ 15 min · Actualización c/30 min"]
        P2["P2 Alta: Función crítica degradada<br/>Acuse ≤ 1 hora"]
        P3["P3 Media: Afectación limitada c/alternativa<br/>Acuse ≤ 1 día hábil"]
        P4["P4 Baja: Consulta / solicitud de mejora<br/>Acuse ≤ 2 días hábiles"]
        I3["3. Diagnóstico<br/>GET /api/v1/health · Logs Nginx/Backend<br/>Estado PG Primario/Réplica · Disco /app/backups"]
        I4["4. Contención y Recuperación<br/>Acciones reversibles · Prohibido borrar datos<br/>Restauración solo con respaldo verificado"]
        I5["5. Comunicación<br/>Notificar folio, impacto y próxima actualización"]
        I6["6. Cierre<br/>Causa raíz, validación de usuario y Post-Mortem (si P1)"]

        I1 --> I2
        I2 --> P1 & P2 & P3 & P4
        P1 & P2 & P3 & P4 --> I3 --> I4 --> I5 --> I6
    end

    subgraph CHG["Gestión de Cambios y Rolling Update detrás de backend_pool (8 Pasos)"]
        C1["1. Registro del cambio<br/>(Motivo, alcance, riesgo, ventana)"]
        C2["2. Revisión de compatibilidad<br/>(API OpenAPI, esquema EF/SQL, /app/uploads)"]
        C3["3. Prueba en ambiente aislado<br/>(Copia anonimizada + migración + restore)"]
        C4["4. Respaldo y plan de reversión<br/>(backup-db.sh + attachments-backup.py)"]
        C5["5. Aprobación funcional y aviso"]
        C6["6. Despliegue gradual en backend_pool<br/>1) Aplicar migraciones compatibles<br/>2) Retirar 'backend' de reverse-proxy.conf -> actualizar -> health check<br/>3) Reincorporar 'backend' y repetir con 'backend-2'"]
        C7{"7. Verificación<br/>post-despliegue<br/>¿Latencia ≤ 2s y 0 errores?"}
        C8["8. Cierre del cambio<br/>(Registrar versión y evidencia)"]
        C_RB["Rollback inmediato:<br/>Reenrutar versión previa compatible"]

        C1 --> C2 --> C3 --> C4 --> C5 --> C6 --> C7
        C7 -- "Sí" --> C8
        C7 -- "No" --> C_RB
    end
```
