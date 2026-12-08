using Microsoft.EntityFrameworkCore;
using TecNM.Residency.Activities;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Companies;
using TecNM.Residency.Projects;
using TecNM.Residency.Students;

namespace TecNM.Residency.Common;

public static class DbSeeder
{
    public static async Task SeedDemoDataAsync(AppDbContext db)
    {
        var roles = await db.Roles.ToListAsync();

        const string demoStudentEmail = "juan.perez@monclova.tecnm.mx";
        if (!await db.Students.AnyAsync(s => s.Email.ToLower() == demoStudentEmail))
        {
            var studentRole = roles.First(r => r.Code == "student");
            if (!await db.UserRoles.AnyAsync(ur => ur.Email.ToLower() == demoStudentEmail && ur.RoleId == studentRole.Id))
            {
                db.UserRoles.Add(new UserRoleAssignment { Email = demoStudentEmail, RoleId = studentRole.Id, IsActive = true });
            }

            db.Students.Add(new Student
            {
                Email = demoStudentEmail,
                ControlNumber = "20680123",
                FirstName = "Juan",
                LastName = "Pérez",
                LastName2 = "Gómez",
                CareerId = 1,
                AcademicPeriodId = 1,
                Gpa = 92.5m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        const string demoAdvisorEmail = "fernando.rivera@monclova.tecnm.mx";
        if (!await db.Advisors.AnyAsync(a => a.Email.ToLower() == demoAdvisorEmail))
        {
            var advisorRole = roles.First(r => r.Code == "advisor");
            if (!await db.UserRoles.AnyAsync(ur => ur.Email.ToLower() == demoAdvisorEmail && ur.RoleId == advisorRole.Id))
            {
                db.UserRoles.Add(new UserRoleAssignment { Email = demoAdvisorEmail, RoleId = advisorRole.Id, IsActive = true });
            }

            db.Advisors.Add(new Advisor
            {
                Email = demoAdvisorEmail,
                Title = "M.C.",
                FullName = "Fernando Rivera López",
                DepartmentId = 1,
                AdvisorType = AdvisorType.Internal,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var allAdvisorsToFix = await db.Advisors.ToListAsync();
        bool changesMade = false;
        foreach (var adv in allAdvisorsToFix)
        {
            if (adv.AdvisorType != AdvisorType.Internal)
            {
                adv.AdvisorType = AdvisorType.Internal;
                changesMade = true;
            }
        }
        var alanAdvisor = await db.Advisors.FirstOrDefaultAsync(a => a.Email.ToLower() == "botello123@monclova.tecnm.mx");
        if (alanAdvisor != null && alanAdvisor.DepartmentId != 4)
        {
            alanAdvisor.DepartmentId = 4;
            changesMade = true;
        }
        if (changesMade)
        {
            await db.SaveChangesAsync();
        }

        const string demoJefeEmail = "jefe.sistemas@monclova.tecnm.mx";
        if (!await db.CareerHeads.AnyAsync(ch => ch.Email.ToLower() == demoJefeEmail))
        {
            var jefeRole = roles.FirstOrDefault(r => r.Code == "jefecarrera");
            if (jefeRole != null && !await db.UserRoles.AnyAsync(ur => ur.Email.ToLower() == demoJefeEmail && ur.RoleId == jefeRole.Id))
            {
                db.UserRoles.Add(new UserRoleAssignment { Email = demoJefeEmail, RoleId = jefeRole.Id, IsActive = true });
            }

            db.CareerHeads.Add(new CareerHead
            {
                Email = demoJefeEmail,
                Title = "Ing.",
                FullName = "Coordinador de Energías Renovables",
                CareerId = 4, // IER
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // 7. Sembrado Idempotente de Empresas Receptoras de muestra.
        if (!await db.Companies.AnyAsync())
        {
            db.Companies.AddRange(
                new Company
                {
                    Name = "Servicios Tecnológicos e Innovación Industrial S.A. de C.V.",
                    Rfc = "STI150610MH2",
                    Sector = "Desarrollo de Software / TI",
                    Address = "Av. Tecnológico #1200, Monclova, Coahuila",
                    ContactName = "Ing. Miguel Ángel Perales",
                    ContactEmail = "mperales@sti-coahuila.mx",
                    ContactPhone = "866-632-9900",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                },
                new Company
                {
                    Name = "Altos Hornos de México S.A.B. de C.V. (AHMSA)",
                    Rfc = "AHM441231AB1",
                    Sector = "Siderúrgico / Metalmecánico",
                    Address = "Prolongación Juárez s/n, Monclova, Coahuila",
                    ContactName = "Ing. Carlos Mendoza Silva",
                    ContactEmail = "cmendoza@ahmsa.com",
                    ContactPhone = "866-649-3000",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                },
                new Company
                {
                    Name = "Ternium México S.A. de C.V.",
                    Rfc = "TME050209TX1",
                    Sector = "Siderúrgico / Industrial",
                    Address = "Carretera 57 Km 12, Monclova, Coahuila",
                    ContactName = "Lic. Elena Torres Cantú",
                    ContactEmail = "etorres@ternium.com.mx",
                    ContactPhone = "866-649-8000",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                },
                new Company
                {
                    Name = "Gunderson-GIMSA S.A. de C.V.",
                    Rfc = "GGI930815KL9",
                    Sector = "Ferroviario / Manufactura",
                    Address = "Av. Industrial #850, Monclova, Coahuila",
                    ContactName = "Ing. Roberto Ramírez Ramos",
                    ContactEmail = "rramirez@gunderson.com.mx",
                    ContactPhone = "866-633-1200",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                },
                new Company
                {
                    Name = "Technotrim de México S. de R.L. de C.V.",
                    Rfc = "TME981102RT4",
                    Sector = "Automotriz / Textil",
                    Address = "Parque Industrial Monclova, Coahuila",
                    ContactName = "Lic. Sofia Villarreal Reyes",
                    ContactEmail = "svillarreal@technotrim.com",
                    ContactPhone = "866-641-5500",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                }
            );
            await db.SaveChangesAsync();
        }

        // Sembrado Idempotente de la empresa institucional para Acreditación InnovaTecNM
        var monclovaTec = await db.Companies.FirstOrDefaultAsync(c =>
            c.Name == "INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA" ||
            (c.LegalName != null && c.LegalName == "INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA") ||
            c.Name.Contains("SUPERIOR DE MONCLOVA"));

        if (monclovaTec == null)
        {
            db.Companies.Add(new Company
            {
                Name = "INSTITUTO TECNOLOGICO SUPERIOR DE MONCLOVA",
                LegalName = "Instituto Tecnológico Superior de Monclova",
                Rfc = "ITM980101AA1",
                Sector = "Educación Superior / Público",
                Address = "Av. Tecnológico s/n, Col. Tecnológico, Monclova, Coahuila",
                ContactName = "Jefatura de Vinculación y Residencias",
                ContactEmail = "vinculacion@monclova.tecnm.mx",
                ContactPhone = "866-639-1400",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // Empresa receptora por defecto para los anteproyectos demo.
        var defaultCompany = await db.Companies
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync();

        // 8. Sembrado Idempotente del anteproyecto vigente y cronograma del estudiante semilla.
        //    Garantiza la cadena referencial student_id -> project_id -> cronograma (weekly_activities).
        var seedStudent = await db.Students.FirstOrDefaultAsync(s => s.ControlNumber == "20680123");
        if (seedStudent != null && !await db.Projects.AnyAsync(p => p.StudentId == seedStudent.Id && p.IsActive))
        {
            var seedProject = new Project
            {
                StudentId = seedStudent.Id,
                CompanyId = defaultCompany?.Id ?? 0,
                Title = "Sistema Integral de Gestión de Residencias Profesionales",
                ProjectType = "Desarrollo Tecnológico",
                ProblemStatement = "La División carece de una herramienta unificada para el registro, dictamen y seguimiento de residencias profesionales.",
                Justification = "Automatizar el proceso de residencia profesional reduce tiempos administrativos y mejora la trazabilidad de los expedientes.",
                GeneralObjective = "Desarrollar un sistema web integral para la gestión del proceso de residencia profesional del TecNM.",
                Status = ProjectStatus.InProgress,
                StartDate = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
                EndDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            seedProject.Objectives.Add(new ProjectObjective
            {
                ObjectiveNumber = 1,
                Description = "Analizar el proceso actual de gestión de residencias profesionales.",
                Status = "completed",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            seedProject.Objectives.Add(new ProjectObjective
            {
                ObjectiveNumber = 2,
                Description = "Diseñar la arquitectura del sistema y el modelo de datos relacional.",
                Status = "in_progress",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            seedProject.Objectives.Add(new ProjectObjective
            {
                ObjectiveNumber = 3,
                Description = "Implementar y desplegar los módulos del sistema en el campus.",
                Status = "pending",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            db.Projects.Add(seedProject);
            await db.SaveChangesAsync();

            var seedActivities = new List<(int Number, string Title)>
            {
                (1, "Análisis de requerimientos del sistema de residencias"),
                (2, "Diseño de base de datos y arquitectura de módulos"),
                (3, "Implementación del registro y dictamen de anteproyectos"),
                (4, "Implementación del cronograma de actividades de 26 semanas")
            };

            foreach (var (number, title) in seedActivities)
            {
                var activity = new WeeklyActivity
                {
                    ProjectId = seedProject.Id,
                    ActivityNumber = number,
                    Title = title,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                for (int w = 1; w <= 26; w++)
                {
                    activity.Progresses.Add(new WeeklyProgress
                    {
                        WeekNumber = w,
                        Status = "pending",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    });
                }

                db.WeeklyActivities.Add(activity);
            }

            await db.SaveChangesAsync();
        }

        // Asignar empresa por defecto a anteproyectos huérfanos o con empresa inexistente.
        var validCompanyIds = (await db.Companies.Select(c => (long?)c.Id).ToListAsync()).ToHashSet();
        var orphanProjects = await db.Projects
            .Where(p => p.CompanyId == 0 || !validCompanyIds.Contains(p.CompanyId))
            .ToListAsync();
        if (orphanProjects.Count > 0 && defaultCompany != null)
        {
            foreach (var p in orphanProjects)
            {
                p.CompanyId = defaultCompany.Id;
            }
            await db.SaveChangesAsync();
        }
    }
}
