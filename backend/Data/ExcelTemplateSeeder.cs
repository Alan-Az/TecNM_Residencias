using System.Data;
using MiniExcelLibs;
using Microsoft.Extensions.Logging;

namespace TecNM.Residency.Common;

public static class ExcelTemplateSeeder
{
    public static void EnsureTemplatesExist(string contentRootPath, ILogger logger)
    {
        var templatesDir = Path.Combine(contentRootPath, "uploads", "templates", "excel");
        if (!Directory.Exists(templatesDir))
        {
            Directory.CreateDirectory(templatesDir);
            logger.LogInformation("Creado directorio de plantillas Excel en: {TemplatesDir}", templatesDir);
        }

        // 1. Plantilla Alumnos (Solo encabezados limpios sin filas de ejemplo ni colores)
        var studentTemplatePath = Path.Combine(templatesDir, "Plantilla_Alumnos.xlsx");
        var studentTable = new DataTable();
        studentTable.Columns.Add("Matricula");
        studentTable.Columns.Add("Apellidos");
        studentTable.Columns.Add("Nombre");
        studentTable.Columns.Add("Sexo");
        studentTable.Columns.Add("Carrera");
        studentTable.Columns.Add("Semestre");
        studentTable.Columns.Add("Email");
        studentTable.Columns.Add("Actividades Complementarias");
        studentTable.Columns.Add("Servicio Social");
        studentTable.Columns.Add("Especiales");

        SaveTemplate(studentTemplatePath, studentTable, logger);

        // 2. Plantilla Empresas (Solo encabezados limpios sin filas de ejemplo ni colores)
        var companyTemplatePath = Path.Combine(templatesDir, "Plantilla_Empresas.xlsx");
        var companyTable = new DataTable();
        companyTable.Columns.Add("Nombre");
        companyTable.Columns.Add("RazonSocial");
        companyTable.Columns.Add("NombreComercial");
        companyTable.Columns.Add("RFC");
        companyTable.Columns.Add("Sector");
        companyTable.Columns.Add("Tamaño");
        companyTable.Columns.Add("Calle");
        companyTable.Columns.Add("Numero");
        companyTable.Columns.Add("Colonia");
        companyTable.Columns.Add("Ciudad");
        companyTable.Columns.Add("Estado");
        companyTable.Columns.Add("CodigoPostal");
        companyTable.Columns.Add("NombreContacto");
        companyTable.Columns.Add("CorreoContacto");
        companyTable.Columns.Add("TeléfonoContacto");
        companyTable.Columns.Add("NumeroConvenio");
        companyTable.Columns.Add("FechaCaducidad");
        companyTable.Columns.Add("EstadoProceso");
        companyTable.Columns.Add("AlcanceConvenio");
        companyTable.Columns.Add("ClavePIT");
        companyTable.Columns.Add("TipoCIA");

        SaveTemplate(companyTemplatePath, companyTable, logger);

        // 3. Plantilla Asesores (Solo encabezados limpios sin filas de ejemplo ni colores)
        var advisorTemplatePath = Path.Combine(templatesDir, "Plantilla_Asesores.xlsx");
        var advisorTable = new DataTable();
        advisorTable.Columns.Add("Nombre");
        advisorTable.Columns.Add("Titulo");
        advisorTable.Columns.Add("Email");
        advisorTable.Columns.Add("Telefono");
        advisorTable.Columns.Add("Departamento");

        SaveTemplate(advisorTemplatePath, advisorTable, logger);
    }

    private static void SaveTemplate(string path, DataTable table, ILogger logger)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}.xlsx");
        try
        {
            MiniExcel.SaveAs(temporaryPath, table);
            File.Move(temporaryPath, path, overwrite: true);
            logger.LogInformation("Plantilla Excel disponible en: {Path}", path);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
