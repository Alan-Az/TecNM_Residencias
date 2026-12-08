import isologoPath from '@/assets/images/tecnm-isologo.svg'
import type { BrandOptions, NavigationItem, NavigationLink } from '@/shared/components'

export interface AuthNavigationContext {
  isAdmin: boolean
  isCoordinator: boolean
  isCareerHead: boolean
  hasRole: (...roles: string[]) => boolean
  hasPermission: (permission: string) => boolean
}

export const mainLayoutConfig: {
  showHeader: boolean
  showSidebar: boolean
  header: BrandOptions
  sidebar: BrandOptions
} = {
  showHeader: true,
  showSidebar: true,
  header: {
    title: 'Tecnológico Nacional de México',
    subtitle: 'Sistema de Residencias Profesionales',
    logo: isologoPath,
    showTitle: true,
    showLogo: true,
  },
  sidebar: {
    title: 'Residencias',
    subtitle: 'Campus Monclova',
    showTitle: true,
    showLogo: false,
  },
}

export function buildSidebarNavigation(auth: AuthNavigationContext): NavigationItem[] {
  const items: NavigationItem[] = [
    { label: 'Panel Principal', to: '/dashboard' },
    { label: 'Formatos Oficiales', to: '/official-templates' },
  ]

  const isStudent = auth.hasRole('student')

  const academicaChildren: NavigationLink[] = []
  if (!isStudent && (auth.isAdmin || auth.isCoordinator || auth.hasPermission('students.manage') || auth.hasPermission('students.profile.view'))) {
    academicaChildren.push({ label: 'Estudiantes', to: '/students' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('advisors.manage') || auth.isCareerHead) {
    academicaChildren.push({ label: 'Asesores', to: '/advisors' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.hasRole('admin', 'departmenthead', 'academic', 'jefecarrera', 'careerhead', 'coordinadora', 'coordinator')) {
    academicaChildren.push({ label: 'Asignación de Asesores', to: '/advisors/assignments' })
  }
  if (!auth.hasRole('student', 'advisor', 'asesor') && (auth.isAdmin || auth.isCoordinator || auth.hasPermission('companies.view') || auth.hasPermission('companies.manage'))) {
    academicaChildren.push({ label: 'Empresas Receptoras', to: '/companies' })
  }
  if (!isStudent && academicaChildren.length > 0) {
    items.push({ label: 'Gestión Académica', children: academicaChildren })
  }

  const residenciaChildren: NavigationLink[] = []
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('projects.proposals')) {
    residenciaChildren.push({ label: 'Propuestas de Proyecto', to: '/projects/proposal' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.isCareerHead || auth.hasPermission('projects.review')) {
    residenciaChildren.push({ label: 'Revisión de Proyectos', to: '/projects/review' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('activities.schedule')) {
    residenciaChildren.push({ label: 'Cronograma de Actividades', to: '/activities/schedule' })
  }
  if (residenciaChildren.length > 0) {
    items.push({ label: 'Residencia Profesional', children: residenciaChildren })
  }

  const evaluacionChildren: NavigationLink[] = []
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('evaluations.advisories')) {
    evaluacionChildren.push({ label: 'Asesorías y Seguimiento', to: '/evaluations' })
  }
  if (auth.isAdmin || auth.isCareerHead || auth.isCoordinator || auth.hasRole('departmenthead', 'academic', 'director', 'coordinadora', 'coordinator')) {
    evaluacionChildren.push({ label: 'Línea de Seguimiento', to: '/evaluations/timeline' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('evaluations.grading') || auth.hasPermission('evaluations.summary.view')) {
    evaluacionChildren.push({ label: 'Calificaciones', to: '/evaluations/grading' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.hasPermission('documents.digital')) {
    evaluacionChildren.push({ label: 'Documentos Digitales', to: '/documents' })
  }
  if (evaluacionChildren.length > 0) {
    items.push({ label: 'Evaluación y Cierre', children: evaluacionChildren })
  }

  const adminChildren: NavigationLink[] = []
  if (!auth.hasRole('vinculacion') && (auth.isAdmin || auth.isCoordinator || auth.hasPermission('admin.reports'))) {
    adminChildren.push({ label: 'Reportes', to: '/admin/reports' })
  }
  if (auth.isAdmin) {
    adminChildren.push({ label: 'Roles y Permisos', to: '/admin/roles' })
    adminChildren.push({ label: 'Carreras', to: '/admin/careers' })
    adminChildren.push({ label: 'Configuración del Sistema', to: '/admin/settings' })
    adminChildren.push({ label: 'Respaldos y Auditoría', to: '/admin/backups' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.isCareerHead || auth.hasRole('departmenthead', 'academic')) {
    adminChildren.push({ label: 'Fechas Límite de Documentos', to: '/admin/document-deadlines' })
  }
  if (auth.isAdmin || auth.isCoordinator || auth.isCareerHead || auth.hasRole('departmenthead', 'academic', 'academico')) {
    adminChildren.push({ label: 'Avisos Masivos', to: '/notifications/broadcast' })
  }
  if (adminChildren.length > 0) {
    items.push({ label: 'Administración', children: adminChildren })
  }

  return items
}
