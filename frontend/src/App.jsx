import { useEffect, useMemo, useRef, useState } from "react";
import { resolveApiUrl, setAuthToken as setApiAuthToken, setUnauthorizedHandler } from "./apiClient.js";
import { formatDate, todayIso, addDaysIso } from "./dates.js";
import {
  canAssignRoutines as canAssignRoutinesFor,
  canAssignTrainers as canAssignTrainersFor,
  canAuthorExercises as canAuthorExercisesFor,
  canManageMachines as canManageMachinesFor,
  getRoleLabel,
  hasPermission,
} from "./auth.js";
import { login as authLogin, me as authMe, registerGym as authRegisterGym } from "./authApi.js";
import {
  toAttendanceLog,
  toBudget,
  toClassTemplate,
  toEquipment,
  toFinancialSummary,
  toGymClass,
  toGymProfile,
  toMember,
  toPlan,
  toProduct,
  toReservations,
  toShift,
  toStaffUser,
} from "./adapters.js";
import {
  checkInApi,
  classesApi,
  exercisesApi,
  financeApi,
  gymProfileApi,
  inventoryApi,
  machinesApi,
  mealPlansApi,
  membersApi,
  operationsApi,
  plansApi,
  progressApi,
  routinesApi,
  staffApi,
} from "./gymApi.js";
import { clearSession, loadSession, saveSession } from "./session.js";
import AccessManagement from "./components/AccessManagement.jsx";
import GymLogo from "./components/GymLogo.jsx";
import AuthScreen from "./components/AuthScreen.jsx";
import CheckInDashboard from "./components/CheckInDashboard.jsx";
import ClassSchedule from "./components/ClassSchedule.jsx";
import ClientForm from "./components/ClientForm.jsx";
import ClientHome from "./components/ClientHome.jsx";
import ExerciseLibrary from "./components/ExerciseLibrary.jsx";
import FinancialDashboard from "./components/FinancialDashboard.jsx";
import GymSetup from "./components/GymSetup.jsx";
import InventoryDashboard from "./components/InventoryDashboard.jsx";
import MachinesDashboard from "./components/MachinesDashboard.jsx";
import MemberDetail from "./components/MemberDetail.jsx";
import MemberProgress from "./components/MemberProgress.jsx";
import MembersTable from "./components/MembersTable.jsx";
import NotificationBell from "./components/NotificationBell.jsx";
import OperationsDashboard from "./components/OperationsDashboard.jsx";
import MemberAssessment from "./components/MemberAssessment.jsx";
import MemberTrainingLog from "./components/MemberTrainingLog.jsx";
import RoutineBuilder from "./components/RoutineBuilder.jsx";
import Tabs from "./components/Tabs.jsx";
import TrainerAssignment from "./components/TrainerAssignment.jsx";

const dashboardSummary = {
  financialSummary: {
    currentMonthRevenue: 18450000,
    previousMonthRevenue: 15100000,
    currentMonthExpenses: 6350000,
    currentMonthPaidPayments: 128,
    monthlyRevenue: [
      { month: "Ene", revenue: 12600000, expenses: 4100000, users: 1 },
      { month: "Feb", revenue: 13900000, expenses: 4650000, users: 2 },
      { month: "Mar", revenue: 14250000, expenses: 4900000, users: 2 },
      { month: "Abr", revenue: 15800000, expenses: 5200000, users: 2 },
      { month: "May", revenue: 15100000, expenses: 5850000, users: 3 },
      { month: "Jun", revenue: 18450000, expenses: 6350000, users: 3 },
    ],
    // Solo para el modo demo: el backend calcula esta serie desde el primer movimiento
    // real. Aqui se siembra un año cerrado mas el actual para que el filtro por año
    // tenga algo que mostrar.
    monthlyHistory: [
      { year: 2025, monthNumber: 1, month: "Ene", revenue: 8200000, expenses: 3400000, users: 1 },
      { year: 2025, monthNumber: 2, month: "Feb", revenue: 8750000, expenses: 3550000, users: 1 },
      { year: 2025, monthNumber: 3, month: "Mar", revenue: 9400000, expenses: 3900000, users: 1 },
      { year: 2025, monthNumber: 4, month: "Abr", revenue: 9100000, expenses: 4250000, users: 1 },
      { year: 2025, monthNumber: 5, month: "May", revenue: 10300000, expenses: 4100000, users: 2 },
      { year: 2025, monthNumber: 6, month: "Jun", revenue: 11250000, expenses: 4600000, users: 2 },
      { year: 2025, monthNumber: 7, month: "Jul", revenue: 10800000, expenses: 4300000, users: 2 },
      { year: 2025, monthNumber: 8, month: "Ago", revenue: 11900000, expenses: 4750000, users: 2 },
      { year: 2025, monthNumber: 9, month: "Sep", revenue: 12400000, expenses: 4900000, users: 2 },
      { year: 2025, monthNumber: 10, month: "Oct", revenue: 11700000, expenses: 5100000, users: 2 },
      { year: 2025, monthNumber: 11, month: "Nov", revenue: 13050000, expenses: 5300000, users: 3 },
      { year: 2025, monthNumber: 12, month: "Dic", revenue: 14800000, expenses: 5950000, users: 3 },
      { year: 2026, monthNumber: 1, month: "Ene", revenue: 12600000, expenses: 4100000, users: 1 },
      { year: 2026, monthNumber: 2, month: "Feb", revenue: 13900000, expenses: 4650000, users: 2 },
      { year: 2026, monthNumber: 3, month: "Mar", revenue: 14250000, expenses: 4900000, users: 2 },
      { year: 2026, monthNumber: 4, month: "Abr", revenue: 15800000, expenses: 5200000, users: 2 },
      { year: 2026, monthNumber: 5, month: "May", revenue: 15100000, expenses: 5850000, users: 3 },
      { year: 2026, monthNumber: 6, month: "Jun", revenue: 18450000, expenses: 6350000, users: 3 },
    ],
    accountsReceivable: [
      {
        receivableId: "rec-001",
        memberName: "Andres Silva",
        planName: "Mensual",
        amount: 95000,
        dueDate: "2026-05-01",
      },
      {
        receivableId: "rec-002",
        memberName: "Valentina Gomez",
        planName: "VIP",
        amount: 180000,
        dueDate: "2026-05-28",
      },
      {
        receivableId: "rec-003",
        memberName: "Miguel Torres",
        planName: "Anual",
        amount: 890000,
        dueDate: "2026-05-30",
      },
      {
        receivableId: "rec-004",
        memberName: "Daniela Ruiz",
        planName: "Mensual",
        amount: 95000,
        dueDate: "2026-06-02",
      },
    ],
    recentExpenses: [
      {
        expenseId: "exp-001",
        category: "Infraestructura",
        description: "Arriendo sede principal",
        amount: 3000000,
        expenseDate: "2026-06-01",
        paymentMethod: "Transferencia",
        provider: "Inmobiliaria Central",
        createdAt: "2026-06-01T13:00:00Z",
      },
      {
        expenseId: "exp-002",
        category: "Servicios",
        description: "Energia, agua e internet",
        amount: 1250000,
        expenseDate: "2026-06-03",
        paymentMethod: "Transferencia",
        provider: "Servicios publicos",
        createdAt: "2026-06-03T16:30:00Z",
      },
      {
        expenseId: "exp-003",
        category: "Maquinaria",
        description: "Mantenimiento de caminadoras",
        amount: 2100000,
        expenseDate: "2026-06-05",
        paymentMethod: "Tarjeta",
        provider: "Tecnifitness",
        createdAt: "2026-06-05T14:00:00Z",
      },
    ],
    recentPayments: [
      {
        paymentId: "pay-001",
        memberName: "Laura Mendoza",
        planName: "VIP",
        amount: 180000,
        currency: "COP",
        method: "Transferencia",
        status: "Paid",
        createdAt: "2026-06-03T14:10:00Z",
        paidAt: "2026-06-03T14:12:00Z",
      },
      {
        paymentId: "pay-002",
        memberName: "Carlos Rojas",
        planName: "Mensual",
        amount: 95000,
        currency: "COP",
        method: "Efectivo",
        status: "Pending",
        createdAt: "2026-06-03T13:40:00Z",
        paidAt: null,
      },
      {
        paymentId: "pay-003",
        memberName: "Natalia Perez",
        planName: "Anual",
        amount: 890000,
        currency: "COP",
        method: "Tarjeta",
        status: "Paid",
        createdAt: "2026-06-02T21:00:00Z",
        paidAt: "2026-06-02T21:01:00Z",
      },
    ],
  },
  members: [
    {
      memberId: "mem-001",
      fullName: "Laura Mendoza",
      email: "laura@example.com",
      phone: "+57 300 111 2233",
      gender: "female",
      birthDate: "1996-04-12",
      age: 30,
      planName: "VIP",
      startDate: "2026-05-20",
      endDate: "2026-07-20",
      daysToExpire: 47,
      status: "Active",
      visualColor: "Green",
      tailwindClass: "bg-green-100 text-green-800",
      bodyMetrics: {
        heightCm: 168,
        weightKg: 62,
        chestCm: 91,
        waistCm: 70,
        hipCm: 96,
      },
    },
    {
      memberId: "mem-002",
      fullName: "Carlos Rojas",
      email: "carlos@example.com",
      phone: "+57 301 555 4488",
      gender: "male",
      birthDate: "1991-11-03",
      age: 34,
      planName: "Mensual",
      startDate: "2026-05-09",
      endDate: "2026-06-07",
      daysToExpire: 4,
      status: "ExpiringSoon",
      visualColor: "Yellow",
      tailwindClass: "bg-yellow-100 text-yellow-800",
      bodyMetrics: {
        heightCm: 178,
        weightKg: 81,
        chestCm: 103,
        waistCm: 86,
        hipCm: 94,
      },
    },
    {
      memberId: "mem-003",
      fullName: "Andres Silva",
      email: "andres@example.com",
      phone: "+57 302 777 9911",
      gender: "male",
      birthDate: "1988-07-21",
      age: 38,
      planName: "Mensual",
      startDate: "2026-04-01",
      endDate: "2026-05-01",
      daysToExpire: -33,
      status: "Expired",
      visualColor: "Red",
      tailwindClass: "bg-red-100 text-red-800",
      bodyMetrics: {
        heightCm: 174,
        weightKg: 89,
        chestCm: 108,
        waistCm: 98,
        hipCm: 101,
      },
    },
  ],
};

const initialGymProfile = {
  gymName: "Power House Gym",
  city: "Bogota",
  adminName: "Maria Rodriguez",
  adminEmail: "admin@powerhousegym.com",
  adminPhone: "+57 300 000 0000",
  adminRole: "Propietario",
  logoUrl: "",
};

const emptyFinancialSummary = {
  currentMonthRevenue: 0,
  previousMonthRevenue: 0,
  currentMonthExpenses: 0,
  currentMonthPaidPayments: 0,
  monthlyRevenue: [],
  monthlyHistory: [],
  accountsReceivable: [],
  recentExpenses: [],
  recentPayments: [],
};

const initialPlans = [
  {
    id: "plan-001",
    name: "Mensual",
    price: 95000,
    durationDays: 30,
    maxClasses: null,
    description: "Acceso completo por 30 dias.",
  },
  {
    id: "plan-002",
    name: "VIP",
    price: 180000,
    durationDays: 30,
    maxClasses: null,
    description: "Acceso completo, clases grupales y seguimiento.",
  },
  {
    id: "plan-003",
    name: "Anual",
    price: 890000,
    durationDays: 365,
    maxClasses: null,
    description: "Pago anual con tarifa preferencial.",
  },
];

const initialAttendanceLogs = [
  {
    id: "att-001",
    memberId: "mem-001",
    fullName: "Laura Mendoza",
    planName: "VIP",
    accessGranted: true,
    checkedAt: "2026-06-05T12:18:00Z",
    checkedOutAt: "2026-06-05T13:26:00Z",
    reason: "Plan activo",
  },
  {
    id: "att-002",
    memberId: "mem-003",
    fullName: "Andres Silva",
    planName: "Mensual",
    accessGranted: false,
    checkedAt: "2026-06-05T12:02:00Z",
    checkedOutAt: null,
    reason: "Plan vencido",
  },
  {
    id: "att-003",
    memberId: "mem-002",
    fullName: "Carlos Rojas",
    planName: "Mensual",
    accessGranted: true,
    checkedAt: "2026-06-04T11:25:00Z",
    checkedOutAt: "2026-06-04T12:40:00Z",
    reason: "Plan por vencer",
  },
  {
    id: "att-004",
    memberId: "mem-001",
    fullName: "Laura Mendoza",
    planName: "VIP",
    accessGranted: true,
    checkedAt: "2026-06-04T22:10:00Z",
    checkedOutAt: "2026-06-04T23:20:00Z",
    reason: "Plan activo",
  },
  {
    id: "att-005",
    memberId: "mem-002",
    fullName: "Carlos Rojas",
    planName: "Mensual",
    accessGranted: true,
    checkedAt: "2026-06-03T23:05:00Z",
    checkedOutAt: "2026-06-04T00:15:00Z",
    reason: "Plan por vencer",
  },
  {
    id: "att-006",
    memberId: "mem-001",
    fullName: "Laura Mendoza",
    planName: "VIP",
    accessGranted: true,
    checkedAt: "2026-06-02T22:40:00Z",
    checkedOutAt: "2026-06-02T23:50:00Z",
    reason: "Plan activo",
  },
  {
    id: "att-007",
    memberId: "mem-001",
    fullName: "Laura Mendoza",
    planName: "VIP",
    accessGranted: true,
    checkedAt: "2026-06-01T15:30:00Z",
    checkedOutAt: "2026-06-01T16:45:00Z",
    reason: "Plan activo",
  },
];

const initialUsers = [
  {
    id: "usr-owner",
    gymId: "gym-demo",
    name: "Maria Rodriguez",
    email: "admin@powerhousegym.com",
    password: "Demo123!",
    role: "owner",
    active: true,
    isDemo: true,
  },
  {
    id: "usr-admin",
    gymId: "gym-demo",
    name: "Santiago Moreno",
    email: "gerencia@powerhousegym.com",
    password: "Demo123!",
    role: "admin",
    active: true,
    isDemo: true,
  },
  {
    id: "usr-reception",
    gymId: "gym-demo",
    name: "Camila Lopez",
    email: "recepcion@powerhousegym.com",
    password: "Demo123!",
    role: "reception",
    active: true,
    isDemo: true,
  },
  {
    id: "usr-trainer",
    gymId: "gym-demo",
    name: "Diego Martinez",
    email: "entrenador@powerhousegym.com",
    password: "Demo123!",
    role: "trainer",
    active: true,
    isDemo: true,
  },
];

const initialClasses = [
  {
    id: "class-001",
    name: "Spinning",
    coach: "Diego Martinez",
    date: "2026-06-11",
    time: "18:00",
    duration: 50,
    capacity: 12,
    room: "Salon cardio",
  },
  {
    id: "class-002",
    name: "Funcional",
    coach: "Paula Herrera",
    date: "2026-06-12",
    time: "07:00",
    duration: 60,
    capacity: 10,
    room: "Zona funcional",
  },
  {
    id: "class-003",
    name: "Yoga",
    coach: "Valeria Castro",
    date: "2026-06-13",
    time: "09:00",
    duration: 60,
    capacity: 15,
    room: "Salon principal",
  },
];

const initialClassCatalog = [
  {
    id: "class-template-001",
    name: "Spinning",
    coach: "Diego Martinez",
    duration: 50,
    capacity: 12,
    room: "Salon cardio",
  },
  {
    id: "class-template-002",
    name: "Funcional",
    coach: "Paula Herrera",
    duration: 60,
    capacity: 10,
    room: "Zona funcional",
  },
  {
    id: "class-template-003",
    name: "Yoga",
    coach: "Valeria Castro",
    duration: 60,
    capacity: 15,
    room: "Salon principal",
  },
];

const initialReservations = [
  {
    id: "reservation-001",
    classId: "class-001",
    memberId: "mem-001",
    status: "confirmed",
    createdAt: "2026-06-10T14:00:00Z",
  },
];

const initialBudgets = [
  { category: "Infraestructura", limit: 4200000, spent: 3000000 },
  { category: "Maquinaria", limit: 3000000, spent: 2100000 },
  { category: "Servicios", limit: 1800000, spent: 1250000 },
];

const initialEquipment = [
  { id: "eq-001", name: "Caminadora 01", category: "Cardio", status: "Operativo", nextMaintenance: "2026-07-05" },
  { id: "eq-002", name: "Bicicleta 03", category: "Cardio", status: "Mantenimiento", nextMaintenance: "2026-06-12" },
  { id: "eq-003", name: "Multiestacion", category: "Fuerza", status: "Operativo", nextMaintenance: "2026-07-20" },
];

const initialShifts = [
  { id: "shift-001", employee: "Diego Martinez", role: "Entrenador", date: "2026-06-11", start: "14:00", end: "22:00", commission: 85000 },
  { id: "shift-002", employee: "Camila Lopez", role: "Recepcion", date: "2026-06-11", start: "06:00", end: "14:00", commission: 0 },
];

const initialProducts = [
  { id: "product-001", sku: "BEB-001", name: "Agua mineral", category: "Bebidas", price: 4000, stock: 28, minimumStock: 8 },
  { id: "product-002", sku: "BEB-002", name: "Bebida hidratante", category: "Bebidas", price: 7000, stock: 14, minimumStock: 6 },
  { id: "product-003", sku: "SNK-001", name: "Barra de proteina", category: "Snacks", price: 8500, stock: 5, minimumStock: 5 },
  { id: "product-004", sku: "SUP-001", name: "Proteina whey 2 lb", category: "Suplementos", price: 145000, stock: 3, minimumStock: 2 },
  { id: "product-005", sku: "ACC-001", name: "Toalla deportiva", category: "Accesorios", price: 25000, stock: 9, minimumStock: 4 },
];

const initialProgressRecords = [
  { id: "progress-001", memberId: "mem-001", date: "2026-03-20", weightKg: 66.2, chestCm: 92, waistCm: 74, hipCm: 98, bodyFatPercentage: 26.5, recordedBy: "Diego Martinez" },
  { id: "progress-002", memberId: "mem-001", date: "2026-04-20", weightKg: 64.8, chestCm: 92, waistCm: 72, hipCm: 97, bodyFatPercentage: 25.1, recordedBy: "Diego Martinez" },
  { id: "progress-003", memberId: "mem-001", date: "2026-05-20", weightKg: 63.4, chestCm: 91, waistCm: 71, hipCm: 96, bodyFatPercentage: 23.9, recordedBy: "Diego Martinez" },
  { id: "progress-004", memberId: "mem-001", date: "2026-06-10", weightKg: 62, chestCm: 91, waistCm: 70, hipCm: 96, bodyFatPercentage: 22.8, recordedBy: "Diego Martinez" },
  { id: "progress-005", memberId: "mem-002", date: "2026-04-09", weightKg: 84, chestCm: 104, waistCm: 90, hipCm: 96, bodyFatPercentage: 24.2, recordedBy: "Diego Martinez" },
  { id: "progress-006", memberId: "mem-002", date: "2026-06-07", weightKg: 81, chestCm: 103, waistCm: 86, hipCm: 94, bodyFatPercentage: 21.7, recordedBy: "Diego Martinez" },
];

const initialProgressGoals = [
  { id: "goal-001", memberId: "mem-001", title: "Llegar a 60 kg", targetValue: 60, unit: "kg", targetDate: "2026-08-20", completed: false, createdAt: "2026-05-20T14:00:00Z" },
  { id: "goal-002", memberId: "mem-001", title: "Reducir cintura", targetValue: 68, unit: "cm", targetDate: "2026-07-31", completed: false, createdAt: "2026-05-20T14:05:00Z" },
  { id: "goal-003", memberId: "mem-002", title: "Completar 12 sesiones", targetValue: 12, unit: "sesiones", targetDate: "2026-07-15", completed: false, createdAt: "2026-06-01T10:00:00Z" },
];

const initialProgressNotes = [
  { id: "note-001", memberId: "mem-001", text: "Buena adherencia al plan. Aumentar progresivamente el trabajo de fuerza en tren inferior.", author: "Diego Martinez", createdAt: "2026-06-10T15:30:00Z" },
  { id: "note-002", memberId: "mem-002", text: "Mejoro la resistencia cardiovascular. Mantener tecnica en sentadilla antes de subir carga.", author: "Diego Martinez", createdAt: "2026-06-07T13:20:00Z" },
];

const registeredGymsStorageKey = "gymflow-registered-gyms";

function loadRegisteredGyms() {
  try {
    const stored = JSON.parse(localStorage.getItem(registeredGymsStorageKey) || "[]");
    return Array.isArray(stored) ? stored : [];
  } catch {
    return [];
  }
}

function saveRegisteredGyms(gyms) {
  localStorage.setItem(registeredGymsStorageKey, JSON.stringify(gyms));
}

function getTrialEndDate() {
  const trialEnd = new Date();
  trialEnd.setDate(trialEnd.getDate() + 14);
  return trialEnd.toISOString();
}

// Nombre de cada seccion en el aviso de carga fallida (ver trackSync).
const syncSliceLabels = {
  members: "Miembros",
  finance: "Finanzas",
  plans: "Planes",
  classes: "Clases",
  classCatalog: "Catalogo de clases",
  products: "Inventario",
  progress: "Progreso",
  operations: "Operaciones",
  machines: "Maquinas",
  exercises: "Ejercicios",
  exercisePresets: "Catalogo sugerido",
  routines: "Rutinas",
  mealPlans: "Planes de alimentacion",
  attendance: "Check-in",
  staff: "Usuarios",
  gymProfile: "Configuracion",
};

function toLocalUser(authUser) {
  return {
    id: authUser.id,
    gymId: authUser.tenantId,
    name: authUser.name,
    email: authUser.email,
    role: authUser.role,
    active: true,
    isDemo: false,
  };
}

function upsertUser(users, user) {
  return [...users.filter((item) => item.email !== user.email), user];
}

export default function App() {
  const [registeredGyms, setRegisteredGyms] = useState(loadRegisteredGyms);
  const [users, setUsers] = useState(() => [
    ...initialUsers,
    ...loadRegisteredGyms().map((gym) => gym.owner),
  ]);
  const [currentUser, setCurrentUser] = useState(null);
  const [authToken, setAuthToken] = useState(null);
  const [isRestoringSession, setIsRestoringSession] = useState(() => Boolean(loadSession()));
  const [apiError, setApiError] = useState(null);
  // Secciones cuya ultima lectura fallo ({ members: "mensaje", ... }) y si la carga inicial sigue en
  // curso. Ver trackSync.
  const [syncIssues, setSyncIssues] = useState({});
  const [isWorkspaceLoading, setIsWorkspaceLoading] = useState(false);
  const [workspaceId, setWorkspaceId] = useState("gym-demo");
  const [onboarding, setOnboarding] = useState({
    status: "active",
    subscriptionPlan: "demo",
    emailVerified: true,
    registeredAt: null,
    trialEndsAt: null,
  });
  const [members, setMembers] = useState(dashboardSummary.members);
  const [financialSummary, setFinancialSummary] = useState(dashboardSummary.financialSummary);
  const [selectedMemberId, setSelectedMemberId] = useState(dashboardSummary.members[0]?.memberId);
  const [editingMemberId, setEditingMemberId] = useState(null);
  // Registrar un cliente ya no cambia de pestana, asi que este aviso es la unica
  // confirmacion de que se guardo: sin el, el formulario se limpia y no pasa nada mas.
  const [memberCreatedNotice, setMemberCreatedNotice] = useState(null);
  const [noticeVisible, setNoticeVisible] = useState(false);
  const [activeTab, setActiveTab] = useState("clients");
  const [registrationTab, setRegistrationTab] = useState("form");
  // La ficha del miembro va debajo de la tabla de "Usuarios registrados": al elegir una fila se baja
  // hasta ella, porque con la tabla paginada la ficha queda fuera de la pantalla.
  const memberProfileRef = useRef(null);
  const [profileSection, setProfileSection] = useState("membership"); // "membership" | "progress"

  function scrollToMemberProfile() {
    requestAnimationFrame(() => memberProfileRef.current?.scrollIntoView({ behavior: "smooth", block: "start" }));
  }
  const [financeIntent, setFinanceIntent] = useState(null);
  const [isSettingsView, setIsSettingsView] = useState(false);
  const [membershipFilter, setMembershipFilter] = useState("all");
  const [theme, setTheme] = useState(() => localStorage.getItem("gym-theme") || "light");
  const [gymProfile, setGymProfile] = useState(initialGymProfile);
  const [plans, setPlans] = useState(initialPlans);
  const [attendanceLogs, setAttendanceLogs] = useState(initialAttendanceLogs);
  const [classes, setClasses] = useState(initialClasses);
  const [classCatalog, setClassCatalog] = useState(initialClassCatalog);
  const [reservations, setReservations] = useState(initialReservations);
  const [budgets, setBudgets] = useState(initialBudgets);
  const [equipment, setEquipment] = useState(initialEquipment);
  const [shifts, setShifts] = useState(initialShifts);
  // Dominio de entrenamiento. Maquinas, rutinas y el catalogo sugerido siguen siendo solo de backend
  // y arrancan vacios en una cuenta demo. La biblioteca de ejercicios es la excepcion: se puede
  // crear en demo para probar la aplicacion, con los archivos viviendo como blob: en la pestana
  // (ver saveDemoExercise).
  const [machines, setMachines] = useState([]);
  const [exercises, setExercises] = useState([]);
  const [exercisePresets, setExercisePresets] = useState([]);
  const [routines, setRoutines] = useState([]);
  const [mealPlans, setMealPlans] = useState([]);
  const [products, setProducts] = useState(initialProducts);
  const [progressRecords, setProgressRecords] = useState(initialProgressRecords);
  const [progressGoals, setProgressGoals] = useState(initialProgressGoals);
  const [progressNotes, setProgressNotes] = useState(initialProgressNotes);
  const isDarkMode = theme === "dark";
  // El servidor ya le devuelve al entrenador solo sus miembros asignados; esto solo cambia como se
  // nombra y se presenta esa lista.
  const isTrainer = currentUser?.role === "trainer";
  // El perfil del miembro (debajo de "Usuarios registrados") junta lo que eran las pestanas Miembros
  // y Progreso. Recepcion ve solo la membresia, el entrenador solo el progreso, y propietario y
  // administrador eligen la seccion.
  const canSeeMembership = hasPermission(currentUser, "membership");
  const canSeeProgress = hasPermission(currentUser, "progress");
  // "Entrenamientos": lo que el socio hizo serie por serie. Lo ve quien prescribe (propietario,
  // administrador y entrenador, este solo de sus socios) y solo con datos reales.
  const canSeeTrainingLog = Boolean(authToken) && canAssignRoutinesFor(currentUser);
  const profileSections = [
    canSeeMembership ? ["membership", "Membresia"] : null,
    canSeeProgress ? ["progress", "Progreso"] : null,
    canSeeTrainingLog ? ["training", "Seguimiento"] : null,
    // Datos de salud: los mismos roles que el seguimiento (recepcion no), y el servidor exige ademas la
    // autorizacion del socio.
    canSeeTrainingLog ? ["assessment", "Evaluacion"] : null,
  ].filter(Boolean);
  const activeProfileSection = profileSections.some(([id]) => id === profileSection)
    ? profileSection
    : profileSections[0]?.[0];
  // Repartir socios entre entrenadores: propietario y administrador (politica GymAdmin).
  const canAssignTrainers = canAssignTrainersFor(currentUser);
  // Programar, borrar clases y editar el catalogo es de propietario y administracion; el entrenador
  // y recepcion solo reservan cupos.
  const canManageClasses = currentUser?.role === "owner" || currentUser?.role === "admin";
  const navigationItems = useMemo(
    () =>
      [
        // El orden agrupa por como se usa el dia a dia: primero la atencion al miembro (registrarlo,
        // consultarlo, dejarlo entrar, medirlo, agendarlo, prescribirle), luego el inventario, y al
        // final lo administrativo — el dinero y las operaciones internas.
        { id: "clients", label: isTrainer ? "Mis miembros" : "Registro", permission: "clients" },
        { id: "checkin", label: "Check-in", permission: "checkin" },
        { id: "classes", label: "Clases", permission: "classes" },
        { id: "routines", label: "Rutinas", permission: "routines" },
        { id: "inventory", label: "Inventario", permission: "inventory" },
        { id: "finance", label: "Finanzas", permission: "finance" },
        { id: "operations", label: "Operaciones", permission: "operations" },
      ].filter((item) => hasPermission(currentUser, item.permission)),
    [currentUser],
  );
  // Maquinas y Ejercicios viven aqui, no en el workspace: son el catalogo de lo que el gimnasio
  // tiene, se monta una vez y luego se consulta desde Rutinas, no algo que se atienda a diario como
  // el check-in o las clases.
  //
  // 🔴 Ojo con los permisos al tocar esta lista: no todos los que entran aqui tienen "setup".
  // Recepcion llega por "machines" y el entrenador por "machines"/"exercises", asi que el boton de
  // engranaje se abre cuando hay *alguna* pestana de esta seccion, no cuando hay permiso de
  // configuracion. Con la condicion anterior, mover estas dos aqui le habria quitado las maquinas a
  // recepcion y las maquinas y los ejercicios al entrenador, sin quitarles el permiso: simplemente no
  // habrian tenido por donde entrar.
  const settingsNavigationItems = useMemo(
    () =>
      [
        { id: "setup", label: "Configuracion", permission: "setup" },
        { id: "access", label: "Usuarios", permission: "users" },
        { id: "machines", label: "Maquinas", permission: "machines" },
        { id: "exercises", label: "Ejercicios", permission: "exercises" },
      ].filter((item) => hasPermission(currentUser, item.permission)),
    [currentUser],
  );
  const pageMeta = {
    finance: {
      eyebrow: "Vista general",
      title: "Panel financiero",
      description: "Controla el rendimiento y los movimientos de tu negocio.",
    },
    clients: isTrainer
      ? {
          eyebrow: "Comunidad",
          title: "Mis miembros",
          description: "Consulta los miembros que tienes asignados y registra su progreso.",
        }
      : {
          eyebrow: "Comunidad",
          title: "Registro de miembros",
          description: "Administra perfiles, planes y progreso de tus miembros.",
        },
    checkin: {
      eyebrow: "Control de acceso",
      title: "Check-in",
      description: "Valida entradas y monitorea la ocupacion del gimnasio.",
    },
    classes: {
      eyebrow: "Agenda y capacidad",
      title: "Clases y reservas",
      description: "Registra las clases del gimnasio, programa sesiones y reserva cupos para los miembros.",
    },
    inventory: {
      eyebrow: "Productos y ventas",
      title: "Inventario",
      description: "Controla productos, precios, existencias y alertas de reposicion.",
    },
    machines: {
      eyebrow: "Sala de entrenamiento",
      title: "Maquinas",
      description: "Registra codigo interno, zona, unidades y estado de cada maquina.",
    },
    exercises: {
      eyebrow: "Sala de entrenamiento",
      title: "Biblioteca de ejercicios",
      description: "Crea ejercicios con imagen, animacion, instrucciones y maquina asociada.",
    },
    routines: {
      eyebrow: "Sala de entrenamiento",
      title: "Rutinas",
      description: "Asigna ejercicios a cada socio para hoy, una semana o un mes.",
    },
    operations: {
      eyebrow: "Administracion interna",
      title: "Operaciones",
      description: "Controla presupuestos, equipos, mantenimiento y personal.",
    },
    setup: {
      eyebrow: "Configuracion",
      title: "Tu gimnasio",
      description: "Personaliza la informacion comercial y los planes.",
    },
    access: {
      eyebrow: "Seguridad",
      title: "Usuarios y permisos",
      description: "Administra accesos y responsabilidades por rol.",
    },
  }[activeTab];

  const selectedMember = useMemo(
    () => members.find((member) => member.memberId === selectedMemberId) || members[0],
    [members, selectedMemberId],
  );

  const editingMember = useMemo(
    () => members.find((member) => member.memberId === editingMemberId) || null,
    [members, editingMemberId],
  );

  const filteredMembers = useMemo(() => {
    if (membershipFilter === "all") {
      return members;
    }

    return members.filter((member) => member.status === membershipFilter);
  }, [members, membershipFilter]);

  const expiringMembers = useMemo(
    () =>
      members
        .filter((member) => member.daysToExpire >= 0 && member.daysToExpire <= 5)
        .sort((a, b) => a.daysToExpire - b.daysToExpire),
    [members],
  );

  function reviewExpiringMember(memberId) {
    setMembershipFilter("ExpiringSoon");
    setSelectedMemberId(memberId);
    setActiveTab("clients");
    setProfileSection("membership");
    setRegistrationTab("list");
  }

  useEffect(() => {
    document.documentElement.classList.toggle("dark", isDarkMode);
    localStorage.setItem("gym-theme", theme);
  }, [isDarkMode, theme]);

  // El fundido al cambiar de pestana se anima aqui y no con `key={activeTab}` en el contenedor.
  // 🔴 Aquella key volvia a montar TODO el contenido en cada cambio de pestana, incluida la pestana
  // Rutinas que se deja montada (oculta) a proposito: el borrador de la rutina, el buscador y los
  // filtros se perdian igual al salir y volver. Animar el elemento existente da el mismo efecto sin
  // destruir el estado de nadie. El primer montaje lo sigue animando la clase .app-content del CSS.
  const contentRef = useRef(null);
  const previousTabRef = useRef(activeTab);
  useEffect(() => {
    if (previousTabRef.current === activeTab) {
      return;
    }
    previousTabRef.current = activeTab;

    const element = contentRef.current;
    if (!element || typeof element.animate !== "function") {
      return;
    }
    if (window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) {
      return;
    }
    element.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 320, easing: "ease-out" });
  }, [activeTab]);

  // Restore a saved backend session so a refresh no longer logs the user out. The stored token is
  // re-validated against the API before it is trusted. Demo accounts are local-only shortcuts with
  // no token and are deliberately not persisted.
  useEffect(() => {
    const stored = loadSession();
    if (!stored) {
      return undefined;
    }

    let cancelled = false;
    setApiAuthToken(stored.token);

    (async () => {
      const result = await authMe();
      if (cancelled) {
        return;
      }

      if (result.ok) {
        const user = toLocalUser(result.user);
        setAuthToken(stored.token);
        setUsers((current) => upsertUser(current, user));
        signInLocalUser(user);
      } else {
        clearSession();
        setApiAuthToken(null);
      }

      setIsRestoringSession(false);
    })();

    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Any 401 from the API means the token is gone or expired: drop the session cleanly.
  useEffect(() => {
    setUnauthorizedHandler(() => {
      clearSession();
      setApiAuthToken(null);
      setAuthToken(null);
      setCurrentUser(null);
    });
  }, []);

  useEffect(() => {
    const reachableTabs = [...navigationItems, ...settingsNavigationItems];
    if (currentUser && !reachableTabs.some((item) => item.id === activeTab)) {
      setActiveTab(navigationItems[0]?.id || "clients");
    }
  }, [activeTab, currentUser, navigationItems, settingsNavigationItems]);

  // El aviso pertenece a la pantalla de Clientes; si el usuario se va y vuelve mas tarde,
  // seguir mostrandolo haria pensar que acaba de registrar a alguien.
  useEffect(() => {
    if (activeTab !== "clients") {
      setMemberCreatedNotice(null);
      setNoticeVisible(false);
    }
  }, [activeTab]);

  // Desvanece el aviso de "Usuario registrado" tras 3 segundos y lo desmonta tras 3.5 segundos.
  useEffect(() => {
    if (!memberCreatedNotice) {
      setNoticeVisible(false);
      return;
    }
    setNoticeVisible(true);
    const fadeTimer = setTimeout(() => {
      setNoticeVisible(false);
    }, 3000);
    const removeTimer = setTimeout(() => {
      setMemberCreatedNotice(null);
    }, 3500);

    return () => {
      clearTimeout(fadeTimer);
      clearTimeout(removeTimer);
    };
  }, [memberCreatedNotice]);

  // ---- Backend-backed workspace loading ----
  // Demo accounts stay on the local mock data; every real (token-backed) gym reads and writes
  // through the API, so its data survives refreshes and is shared across staff and devices.

  const isBackendSession = Boolean(authToken);

  // Surfaces API failures for the actions whose callers do not consume a return value,
  // so a rejected write never fails silently.
  function reportApiError(result) {
    if (!result.ok) {
      setApiError(result.message);
      return false;
    }

    setApiError(null);
    return true;
  }

  // Que secciones no se pudieron leer en la ultima carga, con su nombre para el aviso. Antes un fallo
  // (500, timeout, 403) dejaba la seccion en blanco sin decir nada: Finanzas mostraba $0 bajo un
  // "Datos sincronizados" verde, indistinguible de un gimnasio sin datos.
  function trackSync(slice, result) {
    // Un 401 ya cierra la sesion por su cuenta (apiClient); no es una seccion que reintentar.
    if (result.status === 401) {
      return result.ok;
    }

    setSyncIssues((current) => {
      if (result.ok) {
        if (!(slice in current)) return current;
        const { [slice]: _removed, ...rest } = current;
        return rest;
      }

      return { ...current, [slice]: result.message || "Error desconocido" };
    });
    return result.ok;
  }

  async function refreshMembers() {
    const result = await membersApi.list();
    if (trackSync("members", result)) {
      const mapped = result.data.map(toMember);
      setMembers(mapped);
      setSelectedMemberId((current) => current || mapped[0]?.memberId);
    }
  }

  // Finanzas, Operaciones, Inventario y Check-in solo los lee quien tiene la pestana: el servidor
  // responde 403 a los demas, y ese 403 no es un fallo de carga que haya que anunciar.
  async function refreshFinance(user = currentUser) {
    if (!hasPermission(user, "finance")) return;
    const result = await financeApi.summary();
    if (trackSync("finance", result)) {
      setFinancialSummary(toFinancialSummary(result.data));
    }
  }

  async function refreshPlans() {
    const result = await plansApi.list();
    if (trackSync("plans", result)) {
      setPlans(result.data.map(toPlan));
    }
  }

  async function refreshClasses() {
    const result = await classesApi.list();
    if (trackSync("classes", result)) {
      setClasses(result.data.map(toGymClass));
      setReservations(toReservations(result.data));
    }
  }

  async function refreshClassCatalog() {
    const result = await classesApi.listTemplates();
    if (trackSync("classCatalog", result)) {
      setClassCatalog(result.data.map(toClassTemplate));
    }
  }

  async function refreshProducts(user = currentUser) {
    if (!hasPermission(user, "inventory")) return;
    const result = await inventoryApi.list();
    if (trackSync("products", result)) {
      setProducts(result.data.map(toProduct));
    }
  }

  async function refreshProgress() {
    const result = await progressApi.all();
    if (trackSync("progress", result)) {
      setProgressRecords(result.data.records || []);
      setProgressGoals(result.data.goals || []);
      setProgressNotes(result.data.notes || []);
    }
  }

  async function refreshOperations(user = currentUser) {
    if (!hasPermission(user, "operations")) return;
    const result = await operationsApi.all();
    if (trackSync("operations", result)) {
      setBudgets((result.data.budgets || []).map(toBudget));
      setEquipment((result.data.equipment || []).map(toEquipment));
      setShifts((result.data.shifts || []).map(toShift));
    }
  }

  async function refreshMachines() {
    const result = await machinesApi.list();
    if (trackSync("machines", result)) {
      setMachines(result.data);
    }
  }

  async function refreshExercises() {
    const result = await exercisesApi.list();
    if (trackSync("exercises", result)) {
      setExercises(result.data);
    }
  }

  // El catalogo sugerido en si es constante, pero cada ficha viene marcada con si este gimnasio ya la
  // tiene, asi que hay que releerlo cuando la biblioteca cambia.
  async function refreshExercisePresets() {
    const result = await exercisesApi.presets();
    if (trackSync("exercisePresets", result)) {
      setExercisePresets(result.data);
    }
  }

  async function refreshRoutines() {
    const result = await routinesApi.list();
    if (trackSync("routines", result)) {
      setRoutines(result.data);
    }
  }

  async function refreshMealPlans() {
    const result = await mealPlansApi.list();
    if (trackSync("mealPlans", result)) {
      setMealPlans(result.data);
    }
  }

  // Check-in lo usa la pestana de Check-in y el analisis de Finanzas (hora pico).
  async function refreshAttendance(user = currentUser) {
    if (!hasPermission(user, "checkin") && !hasPermission(user, "finance")) return;
    const result = await checkInApi.recent(50);
    if (trackSync("attendance", result)) {
      setAttendanceLogs(result.data.map(toAttendanceLog));
    }
  }

  async function refreshStaff(gymId) {
    const result = await staffApi.list();
    if (trackSync("staff", result) && gymId) {
      const apiUsers = result.data.map((item) => toStaffUser(item, gymId));
      setUsers((current) => [...current.filter((item) => item.gymId !== gymId), ...apiUsers]);
    }
  }

  async function refreshGymProfile() {
    const result = await gymProfileApi.get();
    if (trackSync("gymProfile", result)) {
      setGymProfile(toGymProfile(result.data));
      setOnboarding({
        status: result.data.approvalStatus === "Approved" ? "active" : "pending_approval",
        subscriptionPlan: result.data.subscriptionPlan || "",
        emailVerified: result.data.emailVerified,
        registeredAt: null,
        trialEndsAt: result.data.trialEndsAt || null,
      });
    }
  }

  async function refreshFromApi(user) {
    setSyncIssues({});
    setIsWorkspaceLoading(true);
    try {
      await Promise.all([
        refreshMembers(),
        refreshPlans(),
        refreshFinance(user),
        refreshProducts(user),
        refreshClasses(),
        refreshClassCatalog(),
        refreshProgress(),
        refreshOperations(user),
        refreshMachines(),
        refreshExercises(),
        refreshAttendance(user),
        refreshStaff(user?.gymId),
        refreshGymProfile(),
        // Rutinas y catalogo sugerido solo los alcanza quien puede prescribir (politica TrainingAuthor:
        // propietario, administrador y entrenador). Para recepcion son 403, y ese 403 acabaria en el
        // banner rojo de error nada mas entrar — el mismo problema que ya obligo a que el socio no pase
        // por aqui (ver signInLocalUser).
        ...(canAssignRoutinesFor(user)
          ? [refreshRoutines(), refreshMealPlans(), refreshExercisePresets()]
          : []),
      ]);
    } finally {
      setIsWorkspaceLoading(false);
    }
  }

  function loadWorkspace(user, registeredGymOverride = null) {
    setSyncIssues({});

    if (user.gymId === "gym-demo") {
      setGymProfile(initialGymProfile);
      setOnboarding({
        status: "active",
        subscriptionPlan: "demo",
        emailVerified: true,
        registeredAt: null,
        trialEndsAt: null,
      });
      setMembers(dashboardSummary.members);
      setFinancialSummary(dashboardSummary.financialSummary);
      setSelectedMemberId(dashboardSummary.members[0]?.memberId);
      setPlans(initialPlans);
      setAttendanceLogs(initialAttendanceLogs);
      setClasses(initialClasses);
      setClassCatalog(initialClassCatalog);
      setReservations(initialReservations);
      setBudgets(initialBudgets);
      setEquipment(initialEquipment);
      setShifts(initialShifts);
      setProducts(initialProducts);
      setProgressRecords(initialProgressRecords);
      setProgressGoals(initialProgressGoals);
      setProgressNotes(initialProgressNotes);
      // El dominio de entrenamiento arranca vacio: no hay archivos falsos que sembrar y la imagen del
      // ejercicio es obligatoria. La biblioteca ya no se queda asi, porque en demo se pueden crear
      // ejercicios a mano; las otras tres pantallas explican que estan vacias.
      setMachines([]);
      setExercises([]);
      setExercisePresets([]);
      setRoutines([]);
      setMealPlans([]);
    } else {
      const registeredGym =
        registeredGymOverride || registeredGyms.find((gym) => gym.id === user.gymId);

      if (registeredGym) {
        setGymProfile(registeredGym.profile);
        setOnboarding(registeredGym.onboarding);
      }

      setMembers([]);
      setFinancialSummary(emptyFinancialSummary);
      setSelectedMemberId(undefined);
      setPlans([]);
      setAttendanceLogs([]);
      setClasses([]);
      setClassCatalog([]);
      setReservations([]);
      setBudgets([]);
      setEquipment([]);
      setShifts([]);
      setProducts([]);
      setProgressRecords([]);
      setProgressGoals([]);
      setProgressNotes([]);
      setMachines([]);
      setExercises([]);
      setExercisePresets([]);
      setRoutines([]);
      setMealPlans([]);

      // Fill in from the API. A freshly registered gym has no rows yet, so it simply stays
      // empty: that is the clean-workspace behaviour, now backed by real data.
      void refreshFromApi(user);
    }

    setWorkspaceId(user.gymId);
  }

  function signInLocalUser(user) {
    // El socio no tiene workspace de gestion que cargar. Si cayera en loadWorkspace, refreshFromApi
    // dispararia sus 11 llamadas de staff, que para su token son 403, y lo primero que veria al
    // entrar seria el banner rojo de error. Su pantalla se pinta sola desde /api/me/summary.
    // Este es el unico punto por el que se entra, asi que cubre tanto el login como el restablecer
    // la sesion guardada.
    if (user.role === "client") {
      setCurrentUser(user);
      return;
    }

    if (workspaceId !== user.gymId) {
      loadWorkspace(user);
    }

    setCurrentUser(user);
    const firstTab = [
      { id: "finance", permission: "finance" },
      { id: "clients", permission: "clients" },
    ].find((item) => hasPermission(user, item.permission));
    setActiveTab(firstTab?.id || "clients");
  }

  // gymCode solo viene de la pestana "Miembro" del login; el personal lo manda nulo.
  async function handleLogin(email, password, gymCode = null) {
    // Demo accounts and in-session-created staff (frontend.js `handleCreateUser`) are local-only
    // mock records with a plaintext `password` field and never reach the backend. Any account with
    // no local `password` (e.g. a real registered gym owner) authenticates against the real API.
    const localUser = users.find((item) => item.email === email);

    if (localUser && localUser.password !== undefined) {
      if (localUser.password !== password) {
        return { ok: false, message: "Correo o contrasena incorrectos." };
      }

      if (!localUser.active) {
        return { ok: false, message: "Este usuario esta inactivo. Contacta al propietario." };
      }

      setApiAuthToken(null);
      clearSession();
      setAuthToken(null);
      signInLocalUser(localUser);
      return { ok: true };
    }

    let result;
    try {
      result = await authLogin(email, password, gymCode);
    } catch {
      return { ok: false, message: "No se pudo conectar con el servidor. Intenta de nuevo." };
    }

    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    const user = toLocalUser(result.user);
    setApiAuthToken(result.token);
    saveSession(result.token, result.user);
    setAuthToken(result.token);
    setUsers((current) => upsertUser(current, user));
    signInLocalUser(user);
    return { ok: true };
  }

  async function handleRegisterGym(form, code) {
    if (!code) {
      return { ok: false, message: "Falta el codigo de invitacion." };
    }

    let result;
    try {
      result = await authRegisterGym(form, code);
    } catch {
      return { ok: false, message: "No se pudo conectar con el servidor. Intenta de nuevo." };
    }

    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    const owner = toLocalUser(result.user);
    const registeredGym = {
      id: owner.gymId,
      profile: {
        gymName: form.gymName.trim(),
        country: form.country.trim(),
        city: form.city.trim(),
        adminName: owner.name,
        adminEmail: owner.email,
        adminPhone: form.phone.trim(),
        adminRole: "Propietario",
      },
      onboarding: {
        status: "pending_approval",
        subscriptionPlan: form.subscriptionPlan,
        emailVerified: false,
        registeredAt: new Date().toISOString(),
        trialEndsAt: getTrialEndDate(),
      },
      owner,
    };
    const updatedGyms = [...registeredGyms, registeredGym];

    setRegisteredGyms(updatedGyms);
    saveRegisteredGyms(updatedGyms);
    setUsers((current) => upsertUser(current, owner));
    setApiAuthToken(result.token);
    saveSession(result.token, result.user);
    setAuthToken(result.token);

    if (form.logoFile) {
      const logoResult = await gymProfileApi.uploadLogo(form.logoFile);
      if (logoResult.ok && logoResult.data?.logoUrl) {
        registeredGym.profile.logoUrl = resolveApiUrl(logoResult.data.logoUrl);
      } else if (!logoResult.ok) {
        setApiError("El gimnasio se creo, pero no se pudo subir el logo. Puedes subirlo desde Configuracion.");
      }
    }

    loadWorkspace(owner, registeredGym);
    setCurrentUser(owner);
    setActiveTab("setup");

    return { ok: true };
  }

  function handleLogout() {
    clearSession();
    setApiAuthToken(null);
    setAuthToken(null);
    setCurrentUser(null);
    // Sin esto, quien cerraba sesion desde Configuracion dejaba la vista activa para el siguiente que
    // entrara en este navegador, que empezaba dentro de una seccion que quiza ni le corresponde.
    setIsSettingsView(false);
    // 🔴 Olvidar el workspace cargado. signInLocalUser solo recarga cuando cambia el gimnasio, asi que
    // con el id puesto, el siguiente que entraba al MISMO gimnasio en este navegador heredaba los datos
    // de la sesion anterior: un entrenador veia en "Mis miembros" la lista completa que habia cargado
    // el propietario (socios que no son suyos), y el propietario la lista recortada del entrenador.
    // Con null, el proximo inicio de sesion pasa por loadWorkspace, que vacia todo y lo pide de nuevo
    // con el token y el rol de quien entra. Los avisos tambien eran de la persona anterior.
    setWorkspaceId(null);
    setApiError(null);
    setSyncIssues({});
  }

  async function handleCreateUser(user) {
    if (!hasPermission(currentUser, "users")) {
      return { ok: false, message: "No tienes permiso para crear usuarios." };
    }

    if (users.some((item) => item.email === user.email)) {
      return { ok: false, message: "Ya existe un usuario con este correo." };
    }

    if (isBackendSession) {
      const result = await staffApi.create({
        name: user.name,
        email: user.email,
        role: user.role,
        password: user.password,
      });
      if (!result.ok) {
        return { ok: false, message: result.message };
      }

      await refreshStaff(currentUser.gymId);
      return { ok: true, message: "Usuario creado correctamente." };
    }

    setUsers((current) => [
      { id: crypto.randomUUID(), ...user, gymId: currentUser.gymId, active: true, isDemo: false },
      ...current,
    ]);
    return { ok: true, message: "Usuario creado correctamente." };
  }

  async function handleToggleUser(userId) {
    if (!hasPermission(currentUser, "users") || userId === currentUser.id) {
      return;
    }

    if (isBackendSession) {
      const result = await staffApi.toggle(userId);
      if (result.ok) {
        await refreshStaff(currentUser.gymId);
      }
      return;
    }

    setUsers((current) =>
      current.map((user) => (user.id === userId ? { ...user, active: !user.active } : user)),
    );
  }

  async function handleCreateClassWithReservation(gymClass, memberId) {
    if (!["owner", "admin", "trainer"].includes(currentUser.role)) {
      return { ok: false, message: "No tienes permiso para programar clases." };
    }

    const member = members.find((item) => item.memberId === memberId);

    if (!member) {
      return { ok: false, message: "Selecciona un miembro para confirmar la reserva." };
    }

    if (member.status === "Suspended") {
      return { ok: false, message: "La mensualidad del miembro esta suspendida." };
    }

    if (member.status === "Expired" || member.daysToExpire < 0) {
      return { ok: false, message: "La mensualidad del miembro esta vencida." };
    }

    if (isBackendSession) {
      // The API validates the member again and creates no class if the member is invalid.
      const result = await classesApi.create({
        name: gymClass.name,
        coach: gymClass.coach,
        date: gymClass.date,
        time: gymClass.time,
        duration: gymClass.duration,
        capacity: gymClass.capacity,
        room: gymClass.room,
        memberId,
      });
      if (!result.ok) {
        return { ok: false, message: result.message };
      }

      await refreshClasses();
      return {
        ok: true,
        message: `Clase creada y reserva confirmada para ${member.fullName}.`,
        id: result.data.id,
      };
    }

    setClasses((current) => [gymClass, ...current]);
    setReservations((current) => [
      {
        id: crypto.randomUUID(),
        classId: gymClass.id,
        memberId,
        status: "confirmed",
        createdAt: new Date().toISOString(),
      },
      ...current,
    ]);

    return { ok: true, message: `Clase creada y reserva confirmada para ${member.fullName}.` };
  }

  async function handleReserveClass(classId, memberId) {
    if (!hasPermission(currentUser, "classes")) {
      return { ok: false, message: "No tienes permiso para reservar clases." };
    }

    const gymClass = classes.find((item) => item.id === classId);
    const member = members.find((item) => item.memberId === memberId);

    if (!gymClass || !member) {
      return { ok: false, message: "Selecciona una clase y un miembro validos." };
    }

    if (member.status === "Suspended") {
      return { ok: false, message: "La mensualidad del miembro esta suspendida." };
    }

    if (member.status === "Expired" || member.daysToExpire < 0) {
      return { ok: false, message: "La mensualidad del miembro esta vencida." };
    }

    const activeReservations = reservations.filter(
      (item) => item.classId === classId && item.status === "confirmed",
    );

    if (activeReservations.some((item) => item.memberId === memberId)) {
      return { ok: false, message: "El miembro ya tiene un cupo en esta clase." };
    }

    if (activeReservations.length >= gymClass.capacity) {
      return { ok: false, message: "La clase ya no tiene cupos disponibles." };
    }

    if (isBackendSession) {
      const result = await classesApi.reserve({ classId, memberId });
      if (!result.ok) {
        return { ok: false, message: result.message };
      }

      await refreshClasses();
      return { ok: true, message: `Reserva confirmada para ${member.fullName}.` };
    }

    setReservations((current) => [
      {
        id: crypto.randomUUID(),
        classId,
        memberId,
        status: "confirmed",
        createdAt: new Date().toISOString(),
      },
      ...current,
    ]);
    return { ok: true, message: `Reserva confirmada para ${member.fullName}.` };
  }

  async function handleCancelReservation(reservationId) {
    if (!hasPermission(currentUser, "classes")) {
      return;
    }

    if (isBackendSession) {
      const result = await classesApi.cancelReservation(reservationId);
      if (!reportApiError(result)) return;

      await refreshClasses();
      return;
    }

    setReservations((current) =>
      current.map((item) => (item.id === reservationId ? { ...item, status: "cancelled" } : item)),
    );
  }

  // Borra la clase programada y, con ella, sus reservas. Solo propietario y administracion: el
  // servidor lo exige igual, esto solo evita ofrecer un boton que fallaria.
  async function handleDeleteClass(classId) {
    if (!canManageClasses) {
      return false;
    }

    if (isBackendSession) {
      const result = await classesApi.remove(classId);
      if (!reportApiError(result)) return false;

      await refreshClasses();
      return true;
    }

    setClasses((current) => current.filter((item) => item.id !== classId));
    setReservations((current) => current.filter((item) => item.classId !== classId));
    return true;
  }

  // ---- Asignacion de socios a entrenadores ---------------------------------------------------
  // Ya no es estado en memoria: se guarda en Members.TrainerId, asi que sobrevive al refresco y la
  // ve todo el personal. Los entrenadores son usuarios reales del gimnasio con rol Entrenador, no
  // seis etiquetas fijas. Solo propietario y administrador escriben (politica GymAdmin).

  // Los usuarios con rol Entrenador de este gimnasio, que es lo que las pantallas ofrecen. Se calcula
  // antes del `return` que muestra el login, asi que currentUser todavia puede ser nulo.
  const currentGymId = currentUser?.gymId;
  const gymTrainers = useMemo(
    () =>
      users
        .filter((user) => user.gymId === currentGymId && user.role === "trainer" && user.active)
        .map((user) => ({ id: user.id, name: user.name }))
        .sort((a, b) => a.name.localeCompare(b.name)),
    [users, currentGymId],
  );

  async function assignTrainer(trainerId, memberIds) {
    if (!canAssignTrainersFor(currentUser)) {
      return { ok: false, message: "Solo el propietario o un administrador pueden asignar entrenadores." };
    }

    if (isBackendSession) {
      const result = await membersApi.assignTrainer(trainerId, memberIds);
      if (!result.ok) {
        return { ok: false, message: result.message };
      }

      await refreshMembers();
      return { ok: true };
    }

    // Cuentas demo: no hay backend, asi que la asignacion se refleja sobre los miembros en memoria.
    // Se pierde al recargar, igual que el resto de los datos de una cuenta demo.
    const trainerName = gymTrainers.find((trainer) => trainer.id === trainerId)?.name || "";
    setMembers((current) =>
      current.map((member) =>
        memberIds.includes(member.memberId) ? { ...member, trainerId, trainerName } : member,
      ),
    );
    return { ok: true };
  }

  const handleAssignMembersToTrainer = (trainerId, memberIds) => assignTrainer(trainerId, memberIds);

  const handleUnassignMemberTrainer = (memberId) => assignTrainer(null, [memberId]);

  /**
   * Habilita la entrada del socio a la app desde su ficha. Devuelve el correo con el que entra y el
   * codigo del gimnasio, que es lo que recepcion tiene que dictarle.
   *
   * La contrasena la escribe quien atiende, no se genera aqui: es la que va a leerle al socio en voz
   * alta, y una cadena aleatoria seria imposible de dictar. Del lado del servidor solo se guarda su
   * hash, asi que despues no hay forma de volver a consultarla — para eso este mismo boton la vuelve
   * a emitir.
   */
  async function handleGrantMemberAccess(memberId, password) {
    if (!hasPermission(currentUser, "membership")) {
      return { ok: false, message: "Tu rol no puede habilitar el acceso de un socio." };
    }

    if (!isBackendSession) {
      return { ok: false, message: "El acceso del socio necesita una cuenta real, no una cuenta demo." };
    }

    const result = await membersApi.grantAccess(memberId, password);
    if (!result.ok) {
      // El servidor explica el caso concreto (sin correo en la ficha, correo ya tomado por otra
      // cuenta) mucho mejor de lo que se puede adivinar aqui.
      return { ok: false, message: result.message };
    }

    return { ok: true, ...result.data };
  }

  // ---- Rutinas -------------------------------------------------------------------------------

  async function handleSaveRoutine(routine) {
    if (!canAssignRoutinesFor(currentUser)) {
      return { ok: false, message: "Tu rol no puede asignar rutinas." };
    }

    if (!isBackendSession) {
      return { ok: false, message: "Las rutinas necesitan una cuenta real, no una cuenta demo." };
    }

    const result = await routinesApi.create(routine);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await refreshRoutines();

    // El socio solo ve las rutinas que cubren hoy (ClientController pide onlyCurrent), asi que
    // decir "ya la ve" en una rutina planificada para la semana que viene era falso — y la tarjeta
    // que aparece justo debajo lo desmentia en el acto con la etiqueta "Fuera de fecha".
    const firstDay = [...(routine.days ?? [])].sort()[0];
    const startsToday = !firstDay || firstDay === todayIso();

    return {
      ok: true,
      message: startsToday
        ? "Rutina asignada. El socio ya la ve en su app."
        : `Rutina asignada. El socio la vera el ${formatDate(firstDay)}.`,
    };
  }

  async function handleDeleteRoutine(routineId) {
    if (!canAssignRoutinesFor(currentUser) || !isBackendSession) {
      return { ok: false, message: "" };
    }

    const result = await routinesApi.remove(routineId);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await refreshRoutines();
    return { ok: true, message: "Rutina retirada." };
  }

  // ---- Planes de alimentacion ----------------------------------------------------------------
  // Mismo permiso que las rutinas: quien puede prescribir el entrenamiento prescribe la dieta. Se
  // asignan desde la misma pantalla y con el mismo calendario, pero son filas aparte, asi que quitar
  // una rutina no se lleva por delante la dieta de esos dias.

  async function handleSaveMealPlan(mealPlan) {
    if (!canAssignRoutinesFor(currentUser)) {
      return { ok: false, message: "Tu rol no puede asignar planes de alimentacion." };
    }

    if (!isBackendSession) {
      return { ok: false, message: "Los planes de alimentacion necesitan una cuenta real, no una cuenta demo." };
    }

    const result = await mealPlansApi.create(mealPlan);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await refreshMealPlans();
    return { ok: true, message: "Dieta asignada. El socio ya la ve en su app." };
  }

  async function handleDeleteMealPlan(mealPlanId) {
    if (!canAssignRoutinesFor(currentUser) || !isBackendSession) {
      return { ok: false, message: "" };
    }

    const result = await mealPlansApi.remove(mealPlanId);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await refreshMealPlans();
    return { ok: true, message: "Dieta retirada." };
  }

  async function handleImportExercisePresets(keys) {
    if (!isBackendSession) {
      return { ok: false, message: "El catalogo necesita una cuenta real, no una cuenta demo." };
    }

    const result = await exercisesApi.importPresets(keys);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    // Tambien las maquinas: el conteo de ejercicios por maquina cambia si el catalogo encontro alguna
    // con el mismo nombre y la asocio.
    await Promise.all([refreshExercises(), refreshExercisePresets(), refreshMachines()]);

    const { imported, skipped, machinesLinked, skippedNames } = result.data;
    const parts = [`${imported} ${imported === 1 ? "ejercicio importado" : "ejercicios importados"}`];
    if (machinesLinked > 0) {
      parts.push(`${machinesLinked} con maquina asociada`);
    }
    if (skipped > 0) {
      parts.push(`${skipped} ya estaban: ${skippedNames.join(", ")}`);
    }

    return {
      ok: true,
      message: `${parts.join(" · ")}. Suben sin foto: subela desde Editar cuando la tengas.`,
    };
  }

  async function handleUpdateBudget(category, limit) {
    if (!hasPermission(currentUser, "operations")) return;

    if (isBackendSession) {
      const result = await operationsApi.saveBudget({ category, monthlyLimit: limit });
      if (reportApiError(result)) {
        await refreshOperations();
      }
      return;
    }

    setBudgets((current) =>
      current.map((budget) => (budget.category === category ? { ...budget, limit } : budget)),
    );
  }

  async function handleCreateEquipment(item) {
    if (!hasPermission(currentUser, "operations")) return;

    if (isBackendSession) {
      const result = await operationsApi.saveEquipment({
        id: item.id || null,
        name: item.name,
        category: item.category,
        status: item.status,
        nextMaintenance: item.nextMaintenance || null,
      });
      if (result.ok) {
        // Tambien Maquinas: un equipo dado de alta aqui es una maquina del dominio de entrenamiento,
        // sin codigo ni zona todavia. Es la misma fila (ver la entidad Equipment).
        await Promise.all([refreshOperations(), refreshMachines()]);
      }
      return;
    }

    setEquipment((current) => [item, ...current]);
  }

  async function handleUpdateEquipmentStatus(equipmentId, status) {
    if (!hasPermission(currentUser, "operations")) return;

    if (isBackendSession) {
      const result = await operationsApi.updateEquipmentStatus(equipmentId, status);
      if (result.ok) {
        // El estado decide si un ejercicio se muestra como disponible (HU-14), asi que hay que
        // releer tambien la biblioteca.
        await Promise.all([refreshOperations(), refreshMachines(), refreshExercises()]);
      }
      return;
    }

    setEquipment((current) =>
      current.map((item) => (item.id === equipmentId ? { ...item, status } : item)),
    );
  }

  // ---- Maquinas y biblioteca de ejercicios --------------------------------------------------
  // Las cinco funciones devuelven { ok, message } porque los componentes muestran el mensaje del
  // servidor tal cual: los conflictos aqui son informativos (un codigo interno ya usado, un nombre
  // repetido) y reescribirlos en el cliente los volveria menos precisos.

  async function handleSaveMachine(machine) {
    if (!isBackendSession) {
      return { ok: false, message: "Las maquinas necesitan una cuenta real, no una cuenta demo." };
    }

    const result = await machinesApi.save(machine);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    // Las tres: la ficha del ejercicio muestra el estado y la zona de su maquina, y Operaciones
    // lista esta misma fila. Sin refrescar Operaciones, una maquina registrada aqui no aparecia en
    // esa pantalla hasta recargar la pagina — y la promesa de este cambio es justamente que son una
    // sola tabla.
    await Promise.all([refreshMachines(), refreshExercises(), refreshOperations()]);
    return { ok: true, message: machine.id ? "Maquina actualizada." : "Maquina registrada." };
  }

  async function handleUpdateMachineStatus(machineId, status) {
    if (!isBackendSession) return { ok: false, message: "" };

    const result = await machinesApi.updateStatus(machineId, status);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    // Tambien Operaciones: es la misma fila, y su bloque de equipos muestra ese estado.
    await Promise.all([refreshMachines(), refreshExercises(), refreshOperations()]);
    return { ok: true, message: `Estado cambiado a ${status}.` };
  }

  async function handleRetireMachine(machineId) {
    if (!isBackendSession) return { ok: false, message: "" };

    const result = await machinesApi.remove(machineId);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await Promise.all([refreshMachines(), refreshExercises(), refreshOperations()]);
    return { ok: true, message: "Maquina dada de baja." };
  }

  /**
   * La biblioteca en una cuenta demo. Es la unica pantalla del dominio de entrenamiento que funciona
   * sin backend, y existe para poder probar la aplicacion sin registrar un gimnasio de verdad.
   *
   * 🔴 La imagen no se sube a ningun sitio: se queda como un `blob:` de esta pestana. Eso es lo que
   * hace posible la pantalla sin servidor y a la vez lo que la limita — un blob muere con la pestana,
   * asi que una ficha demo no sobrevive a un F5, igual que el resto de los datos demo.
   * `ExerciseMedia` reconoce esos URL y los pinta directamente en vez de pedirselos al servidor.
   */
  function saveDemoExercise(exercise, image, animation) {
    const name = exercise.name.trim();

    // El mismo rechazo que da el servidor ante un nombre repetido. Si la cuenta demo aceptara
    // duplicados, probar aqui ensenaria un comportamiento que la cuenta real no tiene.
    const duplicated = exercises.some(
      (item) => item.id !== exercise.id && item.name.toLowerCase() === name.toLowerCase(),
    );
    if (duplicated) {
      return { ok: false, message: `Ya existe un ejercicio llamado "${name}".` };
    }

    const previous = exercises.find((item) => item.id === exercise.id) || null;

    // Al reemplazar un archivo el anterior deja de estar referenciado: sin revocarlo, cada edicion
    // retendria un blob huerfano en memoria hasta cerrar la pestana.
    if (image && previous?.imageUrl) releaseDemoMedia(previous.imageUrl);
    if (animation && previous?.animationUrl) releaseDemoMedia(previous.animationUrl);

    // Se conserva el archivo anterior cuando no se sube otro, que es lo que hace el servidor al
    // editar. La imagen es opcional tanto al crear como al editar: puede subirse despues.
    const saved = {
      id: previous?.id || crypto.randomUUID(),
      name,
      primaryMuscleGroup: exercise.primaryMuscleGroup,
      secondaryMuscleGroups: exercise.secondaryMuscleGroups,
      type: exercise.type,
      movementPattern: exercise.movementPattern,
      minimumLevel: exercise.minimumLevel,
      isCompound: exercise.isCompound,
      instructions: exercise.instructions || "",
      commonMistakes: exercise.commonMistakes || "",
      contraindications: exercise.contraindications,
      isModifiable: Boolean(exercise.isModifiable && exercise.contraindications?.length > 0),
      alternativeExerciseId: exercise.alternativeExerciseId || null,
      alternativeExerciseName:
        exercises.find((item) => item.id === exercise.alternativeExerciseId)?.name || null,
      active: true,
      imageUrl: image ? URL.createObjectURL(image) : previous?.imageUrl || null,
      animationUrl: animation ? URL.createObjectURL(animation) : previous?.animationUrl || null,
      // Una cuenta demo no tiene maquinas — esa pantalla sigue siendo solo de backend — asi que el
      // ejercicio nunca queda asociado a ninguna. Sin maquinas siempre esta disponible, que es la
      // misma regla que aplica el servidor (ExerciseDto.MachineAvailable).
      machines: [],
      machineAvailable: true,
    };

    setExercises((current) =>
      previous ? current.map((item) => (item.id === saved.id ? saved : item)) : [...current, saved],
    );

    return { ok: true, message: previous ? "Ejercicio actualizado." : "Ejercicio creado." };
  }

  function releaseDemoMedia(...urls) {
    urls.filter((url) => url?.startsWith("blob:")).forEach((url) => URL.revokeObjectURL(url));
  }

  async function handleSaveExercise(exercise, image, animation) {
    if (!isBackendSession) {
      return saveDemoExercise(exercise, image, animation);
    }

    // multipart y no JSON: la imagen (opcional) viaja con la ficha cuando se sube.
    const form = new FormData();
    form.append("Name", exercise.name);
    form.append("PrimaryMuscleGroup", exercise.primaryMuscleGroup);
    form.append("SecondaryMuscleGroups", exercise.secondaryMuscleGroups.join(","));
    form.append("Type", exercise.type);
    form.append("MovementPattern", exercise.movementPattern);
    form.append("MinimumLevel", exercise.minimumLevel);
    form.append("IsCompound", String(exercise.isCompound));
    form.append("Instructions", exercise.instructions || "");
    form.append("CommonMistakes", exercise.commonMistakes || "");
    form.append("Contraindications", exercise.contraindications.join(","));
    form.append(
      "IsModifiable",
      String(Boolean(exercise.isModifiable && exercise.contraindications?.length > 0)),
    );
    form.append("MachineIds", exercise.machineIds.join(","));
    if (exercise.alternativeExerciseId) {
      form.append("AlternativeExerciseId", exercise.alternativeExerciseId);
    }
    if (image) form.append("image", image);
    if (animation) form.append("animation", animation);

    const result = exercise.id
      ? await exercisesApi.update(exercise.id, form)
      : await exercisesApi.create(form);

    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    // El conteo de ejercicios por maquina cambia al asociar o desasociar, y el catalogo sugerido
    // lleva un AlreadyInLibrary que queda obsoleto en cuanto la biblioteca cambia — sin releerlo,
    // un ejercicio recien creado sigue ofreciendose para importar, o uno borrado sigue marcado
    // como "ya lo tienes" y no se deja reimportar.
    await Promise.all([refreshExercises(), refreshMachines(), refreshExercisePresets()]);
    return { ok: true, message: exercise.id ? "Ejercicio actualizado." : "Ejercicio creado." };
  }

  async function handleDeleteExercise(exerciseId) {
    // Se borra tambien en demo: una biblioteca de prueba en la que solo se puede acumular no sirve
    // para probar nada, y es la misma lista en memoria.
    if (!isBackendSession) {
      const removed = exercises.find((item) => item.id === exerciseId);
      releaseDemoMedia(removed?.imageUrl, removed?.animationUrl);
      setExercises((current) => current.filter((item) => item.id !== exerciseId));
      return { ok: true, message: "Ejercicio eliminado de la biblioteca." };
    }

    const result = await exercisesApi.remove(exerciseId);
    if (!result.ok) {
      return { ok: false, message: result.message };
    }

    await Promise.all([refreshExercises(), refreshMachines(), refreshExercisePresets()]);
    return { ok: true, message: "Ejercicio eliminado de la biblioteca." };
  }

  async function handleCreateShift(shift) {
    if (!hasPermission(currentUser, "operations")) return;

    if (isBackendSession) {
      const result = await operationsApi.createShift({
        employee: shift.employee,
        role: shift.role,
        date: shift.date,
        startTime: shift.start,
        endTime: shift.end,
        commission: shift.commission,
      });
      if (result.ok) {
        await refreshOperations();
      }
      return;
    }

    setShifts((current) => [shift, ...current]);
  }

  async function handleSaveProduct(product) {
    if (!["owner", "admin"].includes(currentUser.role)) {
      return { ok: false, message: "No tienes permiso para administrar productos." };
    }

    if (!product.name || !product.sku || !product.category || product.price < 0) {
      return { ok: false, message: "Completa los datos obligatorios del producto." };
    }

    const duplicate = products.find(
      (item) => item.id !== product.id && item.sku.toLowerCase() === product.sku.toLowerCase(),
    );
    if (duplicate) {
      return { ok: false, message: "Ya existe un producto con este codigo SKU." };
    }

    if (isBackendSession) {
      const result = await inventoryApi.save({
        id: product.id || null,
        sku: product.sku,
        name: product.name,
        category: product.category,
        price: product.price,
        stock: product.stock,
        minimumStock: product.minimumStock,
      });
      if (!result.ok) {
        return { ok: false, message: result.message };
      }

      await refreshProducts();
      return {
        ok: true,
        message: product.id ? "Producto actualizado correctamente." : "Producto agregado al inventario.",
      };
    }

    if (product.id) {
      setProducts((current) => current.map((item) => (item.id === product.id ? product : item)));
      return { ok: true, message: "Producto actualizado correctamente." };
    }

    setProducts((current) => [{ ...product, id: crypto.randomUUID() }, ...current]);
    return { ok: true, message: "Producto agregado al inventario." };
  }

  async function handleDeleteProduct(productId) {
    if (!["owner", "admin"].includes(currentUser.role)) {
      return;
    }

    if (isBackendSession) {
      const result = await inventoryApi.remove(productId);
      if (result.ok) {
        await refreshProducts();
      }
      return;
    }

    setProducts((current) => current.filter((product) => product.id !== productId));
  }

  async function handleUpdateProductStock(productId, stock) {
    if (!hasPermission(currentUser, "inventory")) {
      return;
    }

    const nextStock = Math.max(0, Math.floor(Number(stock) || 0));

    if (isBackendSession) {
      const result = await inventoryApi.updateStock(productId, nextStock);
      if (reportApiError(result)) {
        await refreshProducts();
      }
      return;
    }

    setProducts((current) =>
      current.map((product) => (product.id === productId ? { ...product, stock: nextStock } : product)),
    );
  }

  // Los botones + y -: una diferencia que el servidor suma al stock que haya en ese momento. Con la
  // cantidad absoluta, dos ventas a la vez (o cinco clics rapidos sobre un estado viejo) dejaban el
  // inventario contando de mas.
  async function handleAdjustProductStock(productId, delta) {
    if (!hasPermission(currentUser, "inventory")) {
      return;
    }

    if (isBackendSession) {
      const result = await inventoryApi.adjustStock(productId, delta);
      if (reportApiError(result)) {
        const updated = toProduct(result.data);
        setProducts((current) => current.map((product) => (product.id === productId ? updated : product)));
      }
      return;
    }

    setProducts((current) =>
      current.map((product) =>
        product.id === productId ? { ...product, stock: Math.max(0, product.stock + delta) } : product,
      ),
    );
  }

  async function handleAddProgressMeasurement(record) {
    if (!hasPermission(currentUser, "progress")) return;

    if (isBackendSession) {
      const result = await progressApi.addRecord({
        memberId: record.memberId,
        date: record.date,
        weightKg: record.weightKg ?? null,
        chestCm: record.chestCm ?? null,
        armCm: record.armCm ?? null,
        waistCm: record.waistCm ?? null,
        hipCm: record.hipCm ?? null,
        legCm: record.legCm ?? null,
        bodyFatPercentage: record.bodyFatPercentage ?? null,
      });
      if (!reportApiError(result)) return;

      // The API also updates the member's current body metrics, so refresh both.
      await Promise.all([refreshProgress(), refreshMembers()]);
      return;
    }

    setProgressRecords((current) => [...current, record]);
    setMembers((current) =>
      current.map((member) =>
        member.memberId === record.memberId
          ? {
              ...member,
              bodyMetrics: {
                ...member.bodyMetrics,
                weightKg: record.weightKg ?? member.bodyMetrics?.weightKg,
                chestCm: record.chestCm ?? member.bodyMetrics?.chestCm,
                armCm: record.armCm ?? member.bodyMetrics?.armCm,
                waistCm: record.waistCm ?? member.bodyMetrics?.waistCm,
                hipCm: record.hipCm ?? member.bodyMetrics?.hipCm,
                legCm: record.legCm ?? member.bodyMetrics?.legCm,
              },
            }
          : member,
      ),
    );
  }

  async function handleAddProgressGoal(goal) {
    if (!hasPermission(currentUser, "progress")) return;

    if (isBackendSession) {
      const result = await progressApi.addGoal({
        memberId: goal.memberId,
        title: goal.title,
        targetValue: goal.targetValue ?? null,
        unit: goal.unit || null,
        targetDate: goal.targetDate || null,
      });
      if (!reportApiError(result)) return;

      await refreshProgress();
      return;
    }

    setProgressGoals((current) => [goal, ...current]);
  }

  async function handleToggleProgressGoal(goalId) {
    if (!hasPermission(currentUser, "progress")) return;

    if (isBackendSession) {
      const result = await progressApi.toggleGoal(goalId);
      if (!reportApiError(result)) return;

      await refreshProgress();
      return;
    }

    setProgressGoals((current) =>
      current.map((goal) => (goal.id === goalId ? { ...goal, completed: !goal.completed } : goal)),
    );
  }

  async function handleAddProgressNote(note) {
    if (!hasPermission(currentUser, "progress")) return;

    if (isBackendSession) {
      const result = await progressApi.addNote({ memberId: note.memberId, text: note.text });
      if (!reportApiError(result)) return;

      await refreshProgress();
      return;
    }

    setProgressNotes((current) => [note, ...current]);
  }

  async function handleCreateMember(member) {
    const normalizedEmail = member.email ? member.email.trim().toLowerCase() : null;
    if (normalizedEmail) {
      const exists = members.some(
        (m) => m.email && m.email.trim().toLowerCase() === normalizedEmail
      );
      if (exists) {
        setApiError("Ya existe un miembro con este correo en este gimnasio.");
        return { ok: false };
      }
    }

    if (isBackendSession) {
      const result = await membersApi.create({
        // El mismo id en cada reintento de esta inscripcion: si la primera si entro, el servidor la
        // devuelve en lugar de crear un segundo socio con su mensualidad y su pago.
        memberId: member.memberId || null,
        fullName: member.fullName,
        email: member.email || null,
        phone: member.phone || null,
        gender: member.gender || null,
        birthDate: member.birthDate || null,
        age: member.age ?? null,
        planName: member.planName || null,
        subscriptionValue: member.subscriptionValue ?? null,
        startDate: member.startDate || null,
        heightCm: member.bodyMetrics?.heightCm ?? null,
        weightKg: member.bodyMetrics?.weightKg ?? null,
        chestCm: member.bodyMetrics?.chestCm ?? null,
        armCm: member.bodyMetrics?.armCm ?? null,
        waistCm: member.bodyMetrics?.waistCm ?? null,
        hipCm: member.bodyMetrics?.hipCm ?? null,
        legCm: member.bodyMetrics?.legCm ?? null,
        paymentStatus: member.paymentStatus || null,
        paymentAmount: member.paymentAmount ?? null,
        paymentMethod: member.paymentMethod || null,
      });
      if (!reportApiError(result)) return { ok: false };

      // Finanzas tambien cambia: la inscripcion pudo registrar un pago o una cuenta
      // por cobrar, y sin este refresh la grafica no se entera hasta recargar.
      //
      // Progreso y Planes por lo mismo: el servidor guarda la biometria de la inscripcion como
      // primera medicion (sin eso la pestana Progreso arrancaba vacia) y crea el plan cuando el
      // nombre es nuevo. Sin releerlos, recepcion inscribe con medidas completas, abre Progreso y
      // lo encuentra vacio, y el plan recien creado no aparece en Configuracion hasta recargar.
      await Promise.all([
        refreshMembers(),
        refreshFinance(),
        refreshProgress(),
        refreshPlans(),
      ]);
      // Se queda en Clientes a proposito: recepcion suele inscribir a varias personas
      // seguidas y saltar a Mensualidad obligaba a volver atras en cada una.
      setSelectedMemberId(result.data.memberId);
      setMemberCreatedNotice(Date.now());
      return { ok: true };
    }

    setMembers((current) => [member, ...current]);

    // Misma regla que en el backend: la biometria de la inscripcion es la primera
    // medicion del cliente, para que Progreso no arranque vacio.
    const metrics = member.bodyMetrics || {};
    if (metrics.weightKg || metrics.chestCm || metrics.armCm || metrics.waistCm || metrics.hipCm || metrics.legCm) {
      setProgressRecords((current) => [
        ...current,
        {
          id: crypto.randomUUID(),
          memberId: member.memberId,
          date: member.startDate,
          weightKg: metrics.weightKg ?? null,
          chestCm: metrics.chestCm ?? null,
          armCm: metrics.armCm ?? null,
          waistCm: metrics.waistCm ?? null,
          hipCm: metrics.hipCm ?? null,
          legCm: metrics.legCm ?? null,
          bodyFatPercentage: null,
          recordedBy: currentUser?.name ?? "Sistema",
        },
      ]);
    }

    if (member.paymentAmount > 0) {
      if (member.paymentStatus === "Paid") {
        handleRegisterPayment({
          memberName: member.fullName,
          planName: member.planName,
          amount: member.paymentAmount,
          method: member.paymentMethod,
        });
      } else if (member.paymentStatus === "Pending") {
        setFinancialSummary((current) => ({
          ...current,
          accountsReceivable: [
            ...current.accountsReceivable,
            {
              receivableId: crypto.randomUUID(),
              memberName: member.fullName,
              planName: member.planName,
              amount: member.paymentAmount,
              dueDate: member.endDate,
            },
          ],
        }));
      }
    }

    setSelectedMemberId(member.memberId);
    setMemberCreatedNotice(Date.now());
    return { ok: true };
  }

  function handleEditMember(member) {
    setEditingMemberId(member.memberId);
    setMemberCreatedNotice(null);
    setRegistrationTab("form");
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function handleCancelEditMember() {
    setEditingMemberId(null);
  }

  async function handleUpdateMember(updatedFields) {
    const normalizedEmail = updatedFields.email ? updatedFields.email.trim().toLowerCase() : null;
    if (normalizedEmail) {
      const exists = members.some(
        (m) => m.memberId !== updatedFields.memberId && m.email && m.email.trim().toLowerCase() === normalizedEmail
      );
      if (exists) {
        setApiError("Ya existe un miembro con este correo en este gimnasio.");
        return { ok: false };
      }
    }

    if (isBackendSession) {
      const result = await membersApi.update(updatedFields.memberId, {
        fullName: updatedFields.fullName,
        email: updatedFields.email || null,
        phone: updatedFields.phone || null,
        gender: updatedFields.gender || null,
        birthDate: updatedFields.birthDate || null,
        age: updatedFields.age ?? null,
        // Solo la altura viaja: peso y perimetros son historial de Progreso y el
        // backend ya no los acepta por esta via.
        heightCm: updatedFields.bodyMetrics?.heightCm ?? null,
      });
      if (!reportApiError(result)) return { ok: false };

      await refreshMembers();
      setEditingMemberId(null);
      return { ok: true };
    }

    setMembers((current) =>
      current.map((member) =>
        member.memberId === updatedFields.memberId
          ? {
              ...member,
              ...updatedFields,
              // bodyMetrics solo trae la altura, asi que hay que fusionarlo: un spread
              // plano borraria peso y perimetros del cliente.
              bodyMetrics: { ...member.bodyMetrics, ...updatedFields.bodyMetrics },
            }
          : member,
      ),
    );
    setEditingMemberId(null);
    return { ok: true };
  }

  async function handleDeleteMember(memberId) {
    if (isBackendSession) {
      const result = await membersApi.remove(memberId);
      if (!reportApiError(result)) return;

      await refreshMembers();
    } else {
      setMembers((current) => current.filter((member) => member.memberId !== memberId));
    }

    if (selectedMemberId === memberId) {
      setSelectedMemberId(undefined);
    }
    if (editingMemberId === memberId) {
      setEditingMemberId(null);
    }
  }

  async function handleCreatePlan(plan) {
    if (isBackendSession) {
      const result = await plansApi.save({
        id: plan.id || null,
        name: plan.name,
        description: plan.description || null,
        price: plan.price,
        durationDays: plan.durationDays,
        maxClasses: plan.maxClasses ?? null,
      });
      if (!reportApiError(result)) return;

      await refreshPlans();
      return;
    }

    setPlans((current) => {
      const existingById = current.find((item) => item.id === plan.id);

      if (existingById) {
        return current.map((item) => (item.id === plan.id ? plan : item));
      }

      const existingByName = current.find((item) => item.name.toLowerCase() === plan.name.toLowerCase());

      if (!existingByName) {
        return [plan, ...current];
      }

      return current.map((item) => (item.id === existingByName.id ? { ...plan, id: existingByName.id } : item));
    });
  }

  async function handleDeletePlan(planId) {
    if (isBackendSession) {
      const result = await plansApi.remove(planId);
      if (!reportApiError(result)) return;

      await refreshPlans();
      return;
    }

    setPlans((current) => current.filter((plan) => plan.id !== planId));
  }

  async function handleSaveClassTemplate(template) {
    if (isBackendSession) {
      const result = await classesApi.saveTemplate({
        id: template.id || null,
        name: template.name,
        coach: template.coach || null,
        duration: template.duration,
        capacity: template.capacity,
        room: template.room || null,
      });
      if (!reportApiError(result)) return;

      await refreshClassCatalog();
      return;
    }

    setClassCatalog((current) => {
      const existingById = current.find((item) => item.id === template.id);

      if (existingById) {
        return current.map((item) => (item.id === template.id ? template : item));
      }

      const existingByName = current.find((item) => item.name.toLowerCase() === template.name.toLowerCase());

      if (!existingByName) {
        return [template, ...current];
      }

      return current.map((item) => (item.id === existingByName.id ? { ...template, id: existingByName.id } : item));
    });
  }

  async function handleDeleteClassTemplate(templateId) {
    if (isBackendSession) {
      const result = await classesApi.removeTemplate(templateId);
      if (!reportApiError(result)) return;

      await refreshClassCatalog();
      return;
    }

    setClassCatalog((current) => current.filter((template) => template.id !== templateId));
  }

  async function handleSaveGymProfile(profile) {
    if (isBackendSession) {
      const result = await gymProfileApi.update({
        gymName: profile.gymName,
        country: profile.country || null,
        city: profile.city || null,
        phone: profile.adminPhone || null,
        adminName: profile.adminName || null,
      });
      if (!reportApiError(result)) return;

      await refreshGymProfile();
      return;
    }

    setGymProfile(profile);

    if (currentUser.gymId === "gym-demo") {
      return;
    }

    setRegisteredGyms((current) => {
      const updated = current.map((gym) =>
        gym.id === currentUser.gymId ? { ...gym, profile } : gym,
      );
      saveRegisteredGyms(updated);
      return updated;
    });
  }

  async function handleUploadGymLogo(file) {
    if (isBackendSession) {
      const result = await gymProfileApi.uploadLogo(file);
      if (!result.ok) {
        reportApiError(result);
        return { ok: false, message: result.message };
      }

      const nextLogoUrl = result.data?.logoUrl ? resolveApiUrl(result.data.logoUrl) : "";
      setGymProfile((current) => ({ ...current, logoUrl: nextLogoUrl }));
      return { ok: true, logoUrl: nextLogoUrl };
    }

    const dataUrl = await new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(typeof reader.result === "string" ? reader.result : "");
      reader.onerror = () => reject(new Error("No se pudo leer el archivo."));
      reader.readAsDataURL(file);
    }).catch(() => "");

    if (!dataUrl) {
      return { ok: false, message: "No se pudo leer el archivo." };
    }

    setGymProfile((current) => ({ ...current, logoUrl: dataUrl }));
    return { ok: true, logoUrl: dataUrl };
  }

  async function handleDeleteGymLogo() {
    if (isBackendSession) {
      const result = await gymProfileApi.deleteLogo();
      if (!result.ok) {
        reportApiError(result);
        return { ok: false, message: result.message };
      }
    }

    setGymProfile((current) => ({ ...current, logoUrl: "" }));
    return { ok: true };
  }

  function calculateMembershipState(endDate) {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const end = new Date(`${endDate}T00:00:00`);
    const daysToExpire = Math.ceil((end - today) / 86400000);

    if (daysToExpire < 0) {
      return {
        daysToExpire,
        status: "Expired",
        visualColor: "Red",
        tailwindClass: "bg-red-100 text-red-800",
      };
    }

    if (daysToExpire <= 5) {
      return {
        daysToExpire,
        status: "ExpiringSoon",
        visualColor: "Yellow",
        tailwindClass: "bg-yellow-100 text-yellow-800",
      };
    }

    return {
      daysToExpire,
      status: "Active",
      visualColor: "Green",
      tailwindClass: "bg-green-100 text-green-800",
    };
  }

  async function handleUpdateMembership(memberId, dates) {
    if (isBackendSession) {
      const result = await membersApi.updateMembership(memberId, {
        startDate: dates.startDate,
        endDate: dates.endDate,
        planName: dates.planName || null,
      });
      if (!reportApiError(result)) return;

      // Planes porque cambiar de plan puede crear uno nuevo, y Finanzas porque la fecha de
      // vencimiento que muestra "Cartera por cobrar" sale de la mensualidad que se acaba de mover.
      await Promise.all([refreshMembers(), refreshPlans(), refreshFinance()]);
      return;
    }

    setMembers((current) =>
      current.map((member) =>
        member.memberId === memberId
          ? {
              ...member,
              ...dates,
              ...calculateMembershipState(dates.endDate),
            }
          : member,
      ),
    );
  }

  async function handleCheckIn(memberId) {
    const member = members.find((item) => item.memberId === memberId);

    if (!member) {
      return null;
    }

    const openAttendance = attendanceLogs.find(
      (log) => log.memberId === memberId && log.accessGranted && !log.checkedOutAt,
    );

    if (openAttendance) {
      return {
        ...openAttendance,
        action: "duplicate",
        reason: "Este miembro ya tiene una entrada activa. Valida la salida antes de registrar otro ingreso.",
      };
    }

    if (isBackendSession) {
      // The API decides access (active / expired / suspended) and records the attempt.
      const result = await checkInApi.checkIn(memberId);
      if (!result.ok) {
        setApiError(result.message);
        return null;
      }

      await refreshAttendance();
      return {
        id: result.data.attendanceId,
        memberId,
        fullName: result.data.memberName,
        planName: member.planName,
        accessGranted: result.data.accessGranted,
        checkedAt: result.data.checkedInAt,
        checkedOutAt: null,
        action: "check-in",
        reason: result.data.reason,
      };
    }

    const isSuspended = member.status === "Suspended";
    const isBlocked = isSuspended || member.status === "Expired" || member.daysToExpire < 0;
    const log = {
      id: crypto.randomUUID(),
      memberId: member.memberId,
      fullName: member.fullName,
      planName: member.planName,
      accessGranted: !isBlocked,
      checkedAt: new Date().toISOString(),
      checkedOutAt: null,
      action: "check-in",
      reason: isBlocked
        ? isSuspended
          ? "Plan suspendido"
          : "Plan vencido"
        : member.status === "ExpiringSoon"
          ? "Plan por vencer"
          : "Plan activo",
    };

    setAttendanceLogs((current) => [log, ...current]);
    return log;
  }

  async function handleCheckOut(memberId) {
    const checkedOutAt = new Date().toISOString();
    const openAttendance = attendanceLogs.find(
      (log) => log.memberId === memberId && log.accessGranted && !log.checkedOutAt,
    );

    if (!openAttendance) {
      return null;
    }

    if (isBackendSession) {
      const result = await checkInApi.checkOut(memberId);
      if (!result.ok) {
        setApiError(result.message);
        return null;
      }

      await refreshAttendance();
      return {
        ...openAttendance,
        checkedOutAt: result.data.checkedOutAt,
        action: "check-out",
        reason: "Salida registrada correctamente.",
      };
    }

    setAttendanceLogs((current) =>
      current.map((log) => (log.id === openAttendance.id ? { ...log, checkedOutAt } : log)),
    );

    return {
      ...openAttendance,
      checkedOutAt,
      action: "check-out",
      reason: "Salida registrada correctamente.",
    };
  }

  function handleRegisterPayment(payment) {
    setFinancialSummary((current) => {
      const updatedRevenue = current.currentMonthRevenue + payment.amount;
      const updatedReceivables = current.accountsReceivable
        .map((receivable) =>
          receivable.receivableId === payment.receivableId
            ? { ...receivable, amount: Math.max(0, receivable.amount - payment.amount) }
            : receivable,
        )
        .filter((receivable) => receivable.amount > 0);
      const updatedMonthlyRevenue = current.monthlyRevenue.map((item, index) =>
        index === current.monthlyRevenue.length - 1 ? { ...item, revenue: updatedRevenue } : item,
      );
      // La vista por año mira la misma cifra desde otra serie: si solo se actualizara
      // una, los dos graficos mostrarian numeros distintos para el mismo mes.
      const updatedMonthlyHistory = (current.monthlyHistory || []).map((item, index, list) =>
        index === list.length - 1 ? { ...item, revenue: updatedRevenue } : item,
      );

      return {
        ...current,
        currentMonthRevenue: updatedRevenue,
        currentMonthPaidPayments: current.currentMonthPaidPayments + 1,
        monthlyRevenue: updatedMonthlyRevenue,
        monthlyHistory: updatedMonthlyHistory,
        accountsReceivable: updatedReceivables,
        recentPayments: [
          {
            paymentId: crypto.randomUUID(),
            memberName: payment.memberName,
            planName: payment.planName,
            amount: payment.amount,
            currency: "COP",
            method: payment.method,
            status: "Paid",
            createdAt: new Date().toISOString(),
            paidAt: new Date().toISOString(),
          },
          ...current.recentPayments,
        ],
      };
    });
  }

  async function handleRenewMembership(memberId, method, paidOnOverride, planNameOverride, paymentId) {
    const member = members.find((item) => item.memberId === memberId);

    if (!member) {
      return { ok: false };
    }

    const plan = plans.find((item) => item.name === (planNameOverride || member.planName));
    // MemberDto no trae un precio negociado por socio: el valor es el del plan, el mismo que se muestra.
    const amount = plan?.price || 0;
    const paidOn = paidOnOverride || todayIso();

    if (isBackendSession) {
      // Un solo POST: el servidor cambia el plan si hace falta y calcula las fechas. Antes venia detras
      // un PUT con "fecha elegida + duracion" que pisaba esa cuenta, y quien renovaba antes de vencer
      // perdia los dias que le quedaban. Si ademas el PUT fallaba, el reintento cobraba dos veces.
      const result = await financeApi.registerPayment({
        memberId,
        amount,
        paymentMethod: method,
        paidAt: paidOn,
        planName: plan?.name || member.planName || null,
        paymentId: paymentId || null,
      });
      if (!reportApiError(result)) return { ok: false };

      await Promise.all([refreshMembers(), refreshFinance()]);
      return { ok: true };
    }

    // Demo: la misma regla que el servidor. El periodo nuevo arranca el dia del pago o el dia que
    // vence el actual, lo que sea despues; una mensualidad que sigue corriendo conserva su inicio.
    const anchor = member.endDate && member.endDate > paidOn ? member.endDate : paidOn;
    const stillRunning = member.endDate && member.endDate >= todayIso() && member.startDate;
    handleUpdateMembership(memberId, {
      startDate: stillRunning ? member.startDate : anchor,
      endDate: addDaysIso(anchor, plan?.durationDays || 30),
      planName: plan?.name || member.planName,
      subscriptionValue: amount,
    });

    handleRegisterPayment({
      memberName: member.fullName,
      planName: plan?.name || member.planName,
      amount,
      method,
    });
    return { ok: true };
  }

  async function handleCollectReceivable(receivable) {
    const result = await financeApi.collectReceivable(receivable.receivableId, { paymentMethod: "Efectivo" });
    if (!reportApiError(result)) return { ok: false };

    await refreshFinance();
    return { ok: true, message: `Cobrado: ${receivable.memberName}.` };
  }

  async function handleVoidPayment(paymentId) {
    const result = await financeApi.voidPayment(paymentId);
    if (!reportApiError(result)) return { ok: false };

    await Promise.all([refreshFinance(), refreshMembers()]);
    // Si un pago posterior ya habia movido la mensualidad, sus fechas no se tocan: hay que decirlo.
    return {
      ok: true,
      message: result.data?.membershipReverted === false
        ? "Pago anulado. La mensualidad no se modifico porque tiene un pago posterior: revisa sus fechas."
        : "Pago anulado.",
    };
  }

  async function handleVoidExpense(expenseId) {
    const result = await financeApi.voidExpense(expenseId);
    if (!reportApiError(result)) return { ok: false };

    await Promise.all([refreshFinance(), refreshOperations()]);
    return { ok: true };
  }

  async function handleToggleSuspend(memberId) {
    if (isBackendSession) {
      const result = await membersApi.toggleSuspend(memberId);
      if (!reportApiError(result)) return;

      await refreshMembers();
      return;
    }

    setMembers((current) =>
      current.map((member) => {
        if (member.memberId !== memberId) {
          return member;
        }

        if (member.status === "Suspended") {
          return { ...member, ...calculateMembershipState(member.endDate) };
        }

        return { ...member, status: "Suspended", tailwindClass: "bg-gray-100 text-gray-800" };
      }),
    );
  }

  async function handleRegisterExpense(expense) {
    if (isBackendSession) {
      const result = await financeApi.registerExpense({
        category: expense.category,
        description: expense.description || null,
        amount: expense.amount,
        expenseDate: expense.expenseDate || null,
        paymentMethod: expense.paymentMethod || null,
        provider: expense.provider || null,
        expenseId: expense.expenseId || null,
      });
      if (!reportApiError(result)) return { ok: false };

      // Budgets track spend from expenses, so refresh operations too.
      await Promise.all([refreshFinance(), refreshOperations()]);
      return { ok: true };
    }

    setBudgets((current) =>
      current.map((budget) =>
        budget.category === expense.category
          ? { ...budget, spent: budget.spent + expense.amount }
          : budget,
      ),
    );

    setFinancialSummary((current) => {
      const updatedExpenses = current.currentMonthExpenses + expense.amount;
      const updatedMonthlyRevenue = current.monthlyRevenue.map((item, index) =>
        index === current.monthlyRevenue.length - 1 ? { ...item, expenses: updatedExpenses } : item,
      );
      const updatedMonthlyHistory = (current.monthlyHistory || []).map((item, index, list) =>
        index === list.length - 1 ? { ...item, expenses: updatedExpenses } : item,
      );

      return {
        ...current,
        currentMonthExpenses: updatedExpenses,
        monthlyRevenue: updatedMonthlyRevenue,
        monthlyHistory: updatedMonthlyHistory,
        recentExpenses: [
          {
            ...expense,
            expenseId: expense.expenseId || crypto.randomUUID(),
            createdAt: new Date().toISOString(),
          },
          ...current.recentExpenses,
        ],
      };
    });
    return { ok: true };
  }

  if (isRestoringSession) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-gray-50 text-sm text-gray-500 dark:bg-gray-900 dark:text-gray-400">
        Restaurando sesion...
      </div>
    );
  }

  if (!currentUser) {
    return <AuthScreen onLogin={handleLogin} onRegisterGym={handleRegisterGym} />;
  }

  const syncIssueLabels = Object.keys(syncIssues).map((slice) => syncSliceLabels[slice] || slice);

  // El socio tiene su propia pantalla, no el panel de gestion con las pestanas escondidas: sin
  // ningun permiso en roleConfig veria un dashboard vacio sin explicacion.
  if (currentUser.role === "client") {
    return (
      <ClientHome
        user={currentUser}
        onLogout={handleLogout}
        isDarkMode={isDarkMode}
        onToggleTheme={() => setTheme(isDarkMode ? "light" : "dark")}
      />
    );
  }

  return (
    <main className="app-shell min-h-screen text-slate-950 transition-colors dark:text-slate-50">
      {apiError ? (
        <div className="fixed inset-x-0 top-0 z-50 flex justify-center px-4 pt-3">
          <div className="flex w-full max-w-2xl items-start gap-3 rounded-lg border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800 shadow-lg dark:border-rose-900 dark:bg-rose-950 dark:text-rose-200">
            <span className="flex-1">{apiError}</span>
            <button
              type="button"
              onClick={() => setApiError(null)}
              className="font-semibold text-rose-600 hover:text-rose-800 dark:text-rose-300 dark:hover:text-rose-100"
            >
              Cerrar
            </button>
          </div>
        </div>
      ) : null}

      {memberCreatedNotice && activeTab === "clients" ? (
        <div
          className={`fixed inset-x-0 top-5 z-50 flex justify-center px-4 pointer-events-none transition-all duration-500 ${
            noticeVisible ? "opacity-100 translate-y-0" : "opacity-0 -translate-y-2"
          }`}
          aria-live="polite"
        >
          <div className="flex items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50/95 px-4 py-2.5 text-sm font-medium text-emerald-800 shadow-lg backdrop-blur-sm dark:border-emerald-800 dark:bg-emerald-950/90 dark:text-emerald-200">
            <svg className="h-5 w-5 text-emerald-600 dark:text-emerald-400" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true">
              <path fillRule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zm3.857-9.809a.75.75 0 00-1.214-.882l-3.483 4.79-1.88-1.88a.75.75 0 10-1.06 1.061l2.5 2.5a.75.75 0 001.137-.089l4-5.5z" clipRule="evenodd" />
            </svg>
            <span>Usuario registrado</span>
          </div>
        </div>
      ) : null}

      <div className="pointer-events-none fixed inset-0 overflow-hidden" aria-hidden="true">
        <div className="absolute -right-40 -top-48 h-[32rem] w-[32rem] animate-float-slow rounded-full bg-emerald-200/30 blur-3xl dark:bg-emerald-900/10" />
        <div className="absolute -bottom-64 left-1/3 h-[34rem] w-[34rem] animate-float rounded-full bg-cyan-100/40 blur-3xl dark:bg-cyan-950/10" />
      </div>

      <div className="relative mx-auto min-h-screen max-w-[1600px] lg:grid lg:grid-cols-[264px_minmax(0,1fr)]">
        <aside className="hidden border-r border-slate-200/80 bg-white/80 px-4 py-5 backdrop-blur-xl dark:border-slate-800 dark:bg-slate-950/80 lg:sticky lg:top-0 lg:flex lg:h-screen lg:flex-col">
          <div className="flex items-center gap-3 px-2">
            <div className="flex h-11 w-11 items-center justify-center rounded-2xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/25">
              <svg viewBox="0 0 24 24" className="h-6 w-6" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                <path d="M6 7v10M3.5 9.5v5M18 7v10M20.5 9.5v5M6 12h12" strokeLinecap="round" />
              </svg>
            </div>
            <div className="min-w-0">
              <p className="truncate text-base font-bold tracking-tight text-slate-950 dark:text-white">Gym Assist</p>
              <p className="truncate text-xs text-slate-500 dark:text-slate-400">Management suite</p>
            </div>
          </div>

          <div className="mt-8 px-2">
            <p className="text-[11px] font-bold uppercase tracking-[0.18em] text-slate-400">
              {isSettingsView ? "Configuracion" : "Workspace"}
            </p>
          </div>
          {isSettingsView ? (
            <button
              type="button"
              onClick={() => {
                setIsSettingsView(false);
                setActiveTab(navigationItems[0]?.id || "clients");
              }}
              className="mb-1 mt-2 flex items-center gap-2 rounded-xl px-3 py-2 text-sm font-semibold text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 dark:text-slate-400 dark:hover:bg-slate-900 dark:hover:text-white"
            >
              <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                <path d="M19 12H5M11 18l-6-6 6-6" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
              Volver
            </button>
          ) : null}
          <Tabs
            tabs={isSettingsView ? settingsNavigationItems : navigationItems}
            activeTab={activeTab}
            onChange={setActiveTab}
            variant="sidebar"
          />

          <div className="mt-auto space-y-3">
            <div className="rounded-2xl bg-slate-950 p-4 text-white shadow-xl shadow-slate-950/10 dark:bg-slate-900">
              <div className="flex items-center gap-2">
                <span className="relative flex h-2.5 w-2.5">
                  <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-60" />
                  <span className="relative inline-flex h-2.5 w-2.5 rounded-full bg-emerald-400" />
                </span>
                <p className="text-xs font-semibold text-emerald-300">Sistema operativo</p>
              </div>
              <div className="mt-2 flex items-center gap-2.5">
                {gymProfile.logoUrl ? (
                  <GymLogo
                    src={gymProfile.logoUrl}
                    name={gymProfile.gymName}
                    className="h-9 w-9 rounded-lg border-white/15 bg-white"
                    textClassName="text-xs font-black"
                  />
                ) : null}
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold">{gymProfile.gymName}</p>
                  <p className="mt-0.5 text-xs text-slate-400">
                    {members.length} {isTrainer ? "miembros asignados" : "miembros registrados"}
                  </p>
                </div>
              </div>
            </div>

            <div className="flex items-center gap-3 rounded-2xl border border-slate-200/80 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
              <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-emerald-100 text-sm font-bold text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">
                {currentUser.name.split(" ").map((name) => name[0]).slice(0, 2).join("")}
              </div>
              <div className="min-w-0 flex-1">
                <p className="truncate text-sm font-semibold text-slate-900 dark:text-white">{currentUser.name}</p>
                <p className="truncate text-xs text-slate-500 dark:text-slate-400">{getRoleLabel(currentUser.role)}</p>
              </div>
              <button
                type="button"
                onClick={() => setTheme(isDarkMode ? "light" : "dark")}
                className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 dark:hover:bg-slate-800 dark:hover:text-white"
                aria-label={isDarkMode ? "Activar modo claro" : "Activar modo oscuro"}
                aria-pressed={isDarkMode}
              >
                {isDarkMode ? (
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                    <circle cx="12" cy="12" r="4" />
                    <path d="M12 2v2M12 20v2M4.93 4.93l1.42 1.42M17.65 17.65l1.42 1.42M2 12h2M20 12h2M4.93 19.07l1.42-1.42M17.65 6.35l1.42-1.42" strokeLinecap="round" />
                  </svg>
                ) : (
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                    <path d="M21 12.8A9 9 0 1 1 11.2 3 7 7 0 0 0 21 12.8Z" strokeLinejoin="round" />
                  </svg>
                )}
              </button>
            </div>
            <button
              type="button"
              onClick={handleLogout}
              className="h-10 w-full rounded-xl text-sm font-semibold text-slate-500 transition hover:bg-rose-50 hover:text-rose-600 dark:hover:bg-rose-950/20"
            >
              Cerrar sesion
            </button>
          </div>
        </aside>

        <div className="min-w-0">
          <header className="sticky top-0 z-30 border-b border-slate-200/70 bg-white/75 px-4 py-3 backdrop-blur-xl dark:border-slate-800 dark:bg-slate-950/75 lg:hidden">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-3">
                <div className="flex h-10 w-10 items-center justify-center rounded-2xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/20">
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
                    <path d="M6 7v10M3.5 9.5v5M18 7v10M20.5 9.5v5M6 12h12" strokeLinecap="round" />
                  </svg>
                </div>
                <div>
                  <p className="text-sm font-bold text-slate-950 dark:text-white">Gym Assist</p>
                  <p className="text-xs text-slate-500 dark:text-slate-400">{gymProfile.gymName}</p>
                </div>
              </div>
              <div className="flex gap-2">
                <button
                  type="button"
                  onClick={() => setTheme(isDarkMode ? "light" : "dark")}
                  className="flex h-10 w-10 items-center justify-center rounded-xl border border-slate-200 bg-white text-slate-600 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
                  aria-label={isDarkMode ? "Activar modo claro" : "Activar modo oscuro"}
                >
                {isDarkMode ? (
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                    <circle cx="12" cy="12" r="4" />
                    <path d="M12 2v2M12 20v2M4.93 4.93l1.42 1.42M17.65 17.65l1.42 1.42M2 12h2M20 12h2M4.93 19.07l1.42-1.42M17.65 6.35l1.42-1.42" strokeLinecap="round" />
                  </svg>
                ) : (
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                    <path d="M21 12.8A9 9 0 1 1 11.2 3 7 7 0 0 0 21 12.8Z" strokeLinejoin="round" />
                  </svg>
                )}
                </button>
                <button
                  type="button"
                  onClick={handleLogout}
                  className="flex h-10 items-center justify-center rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-600 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
                >
                  Salir
                </button>
              </div>
            </div>
          </header>

          <div className="flex items-center gap-2 border-b border-slate-200/70 bg-white/60 px-4 py-2 backdrop-blur dark:border-slate-800 dark:bg-slate-950/60 lg:hidden">
            {isSettingsView ? (
              <button
                type="button"
                onClick={() => {
                  setIsSettingsView(false);
                  setActiveTab(navigationItems[0]?.id || "clients");
                }}
                className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 dark:text-slate-400 dark:hover:bg-slate-900 dark:hover:text-white"
                aria-label="Volver al menu principal"
              >
                <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                  <path d="M19 12H5M11 18l-6-6 6-6" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </button>
            ) : null}
            <Tabs
              tabs={isSettingsView ? settingsNavigationItems : navigationItems}
              activeTab={activeTab}
              onChange={setActiveTab}
              variant="mobile"
            />
          </div>

          <div ref={contentRef} className="app-content px-4 py-6 sm:px-6 lg:px-8 lg:py-8 xl:px-10">
            <header className="mb-7 flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
              <div>
                <p className="text-xs font-bold uppercase tracking-[0.18em] text-emerald-600 dark:text-emerald-400">
                  {pageMeta.eyebrow}
                </p>
                <h1 className="mt-1 text-3xl font-bold tracking-tight text-slate-950 dark:text-white">
                  {pageMeta.title}
                </h1>
                <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">{pageMeta.description}</p>
              </div>
              <div className="flex flex-col items-end gap-2">
                <div className="flex items-center gap-2">
                  {hasPermission(currentUser, "membership") ? (
                    <NotificationBell expiringMembers={expiringMembers} onReviewMember={reviewExpiringMember} />
                  ) : null}
                  {settingsNavigationItems.length > 0 ? (
                    <button
                      type="button"
                      onClick={() =>
                        setIsSettingsView((current) => {
                          const next = !current;
                          setActiveTab(
                            next
                              ? settingsNavigationItems[0]?.id || "setup"
                              : navigationItems[0]?.id || "clients",
                          );
                          return next;
                        })
                      }
                      className={`flex h-10 w-10 items-center justify-center rounded-2xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/25 transition duration-200 hover:-translate-y-0.5 hover:scale-105 hover:bg-emerald-600 active:translate-y-0 active:scale-95 ${
                        isSettingsView ? "ring-2 ring-emerald-300 ring-offset-2 ring-offset-white dark:ring-offset-slate-950" : ""
                      }`}
                      aria-label="Configuracion"
                      aria-pressed={isSettingsView}
                    >
                      <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
                        <circle cx="12" cy="12" r="3" />
                        <path d="M19.4 15a1.7 1.7 0 0 0 .34 1.88l.06.06-2.83 2.83-.06-.06A1.7 1.7 0 0 0 15 19.4a1.7 1.7 0 0 0-1 .6 1.7 1.7 0 0 0-.4 1.1V21h-4v-.09A1.7 1.7 0 0 0 8.6 19.4a1.7 1.7 0 0 0-1.88.34l-.06.06-2.83-2.83.06-.06A1.7 1.7 0 0 0 4.6 15a1.7 1.7 0 0 0-.6-1 1.7 1.7 0 0 0-1.1-.4H3v-4h.09A1.7 1.7 0 0 0 4.6 8.6a1.7 1.7 0 0 0-.34-1.88l-.06-.06 2.83-2.83.06.06A1.7 1.7 0 0 0 9 4.6a1.7 1.7 0 0 0 1-.6 1.7 1.7 0 0 0 .4-1.1V3h4v.09A1.7 1.7 0 0 0 15.4 4.6a1.7 1.7 0 0 0 1.88-.34l.06-.06 2.83 2.83-.06.06A1.7 1.7 0 0 0 19.4 9c.13.39.36.74.67 1 .31.27.7.41 1.11.4H21v4h-.09A1.7 1.7 0 0 0 19.4 15Z" strokeLinecap="round" strokeLinejoin="round" />
                      </svg>
                    </button>
                  ) : null}
                </div>
                <div className="flex items-center gap-3">
                  <div className="hidden items-center gap-2 rounded-full border border-slate-200/80 bg-white/80 px-3 py-2 text-xs font-medium text-slate-500 shadow-sm dark:border-slate-800 dark:bg-slate-900/80 dark:text-slate-400 sm:flex">
                    <span
                      className={`h-2 w-2 rounded-full ${
                        isWorkspaceLoading ? "animate-pulse bg-slate-400" : syncIssueLabels.length > 0 ? "bg-rose-500" : "bg-emerald-500"
                      }`}
                    />
                    {isWorkspaceLoading
                      ? "Cargando datos..."
                      : syncIssueLabels.length > 0
                        ? "Datos incompletos"
                        : "Datos sincronizados"}
                  </div>
                  <div className="rounded-full border border-slate-200/80 bg-white/80 px-3 py-2 text-xs font-semibold text-slate-600 shadow-sm dark:border-slate-800 dark:bg-slate-900/80 dark:text-slate-300">
                    {new Intl.DateTimeFormat("es-CO", { day: "2-digit", month: "short", year: "numeric" }).format(new Date())}
                  </div>
                </div>
              </div>
            </header>

            {onboarding.status === "pending_approval" ? (
              <div className="mb-6 flex flex-col gap-3 rounded-2xl border border-amber-200 bg-amber-50 px-5 py-4 text-amber-950 dark:border-amber-900 dark:bg-amber-950/30 dark:text-amber-100 sm:flex-row sm:items-center sm:justify-between">
                <div>
                  <p className="text-sm font-bold">Registro recibido, aprobacion pendiente</p>
                  <p className="mt-1 text-sm text-amber-800 dark:text-amber-200">
                    Tu espacio ya esta disponible durante la prueba. Confirma tu correo y espera la validacion del equipo.
                  </p>
                </div>
                <div className="shrink-0 rounded-xl bg-white/70 px-3 py-2 text-xs font-semibold dark:bg-slate-950/40">
                  Prueba hasta{" "}
                  {new Intl.DateTimeFormat("es-CO", {
                    day: "2-digit",
                    month: "short",
                    year: "numeric",
                  }).format(new Date(onboarding.trialEndsAt))}
                </div>
              </div>
            ) : null}

            {isBackendSession && !isWorkspaceLoading && syncIssueLabels.length > 0 ? (
              <div
                role="alert"
                className="mb-6 flex flex-col gap-3 rounded-2xl border border-rose-200 bg-rose-50 px-5 py-4 text-rose-900 dark:border-rose-900 dark:bg-rose-950/40 dark:text-rose-100 sm:flex-row sm:items-center sm:justify-between"
              >
                <div>
                  <p className="text-sm font-bold">No se pudieron cargar algunos datos</p>
                  <p className="mt-1 text-sm text-rose-800 dark:text-rose-200">
                    {syncIssueLabels.join(", ")}. Lo que ves en esas secciones puede estar vacio o incompleto: no
                    significa que no haya informacion.
                  </p>
                </div>
                <button
                  type="button"
                  onClick={() => void refreshFromApi(currentUser)}
                  className="h-10 shrink-0 rounded-xl bg-rose-600 px-4 text-sm font-semibold text-white transition hover:bg-rose-700"
                >
                  Reintentar
                </button>
              </div>
            ) : null}

            <div className="mt-6">
        {activeTab === "finance" ? (
          <FinancialDashboard
            isLoading={isBackendSession && isWorkspaceLoading && financialSummary === emptyFinancialSummary}
            summary={financialSummary}
            currency="COP"
            memberCount={members.length}
            members={members}
            plans={plans}
            attendanceLogs={attendanceLogs}
            onRegisterExpense={handleRegisterExpense}
            onRenewMembership={handleRenewMembership}
            onToggleSuspend={handleToggleSuspend}
            // Corregir dinero solo con datos reales: en demo no hay servidor que conserve la anulacion.
            onCollectReceivable={isBackendSession ? handleCollectReceivable : undefined}
            onVoidPayment={isBackendSession ? handleVoidPayment : undefined}
            onVoidExpense={isBackendSession ? handleVoidExpense : undefined}
            initialAction={financeIntent?.action || null}
            initialPaymentQuery={financeIntent?.memberName || ""}
            onInitialActionConsumed={() => setFinanceIntent(null)}
          />
        ) : null}

        {activeTab === "clients" ? (
          <section className="space-y-6">
            {/* El entrenador no registra miembros: ve solo la lista de los suyos, sin pestanas. */}
            {!isTrainer ? (
              <div className="border-b border-gray-200 dark:border-gray-700">
                <nav className="-mb-px flex space-x-6" aria-label="Secciones de registro">
                  <button
                    type="button"
                    onClick={() => setRegistrationTab("form")}
                    className={`flex items-center gap-2 border-b-2 py-3 text-sm font-semibold transition ${
                      registrationTab === "form"
                        ? "border-emerald-500 text-emerald-600 dark:border-emerald-400 dark:text-emerald-400"
                        : "border-transparent text-gray-500 hover:border-gray-300 hover:text-gray-700 dark:text-gray-400 dark:hover:border-gray-600 dark:hover:text-gray-200"
                    }`}
                  >
                    <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                      <path d="M16 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" strokeLinecap="round" strokeLinejoin="round" />
                      <circle cx="8.5" cy="7" r="4" strokeLinecap="round" strokeLinejoin="round" />
                      <line x1="20" y1="8" x2="20" y2="14" strokeLinecap="round" strokeLinejoin="round" />
                      <line x1="23" y1="11" x2="17" y2="11" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                    {editingMember ? "Editar miembro" : "Nuevo registro"}
                  </button>
                  <button
                    type="button"
                    onClick={() => setRegistrationTab("list")}
                    className={`flex items-center gap-2 border-b-2 py-3 text-sm font-semibold transition ${
                      registrationTab === "list"
                        ? "border-emerald-500 text-emerald-600 dark:border-emerald-400 dark:text-emerald-400"
                        : "border-transparent text-gray-500 hover:border-gray-300 hover:text-gray-700 dark:text-gray-400 dark:hover:border-gray-600 dark:hover:text-gray-200"
                    }`}
                  >
                    <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                      <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" strokeLinecap="round" strokeLinejoin="round" />
                      <circle cx="9" cy="7" r="4" strokeLinecap="round" strokeLinejoin="round" />
                      <path d="M23 21v-2a4 4 0 0 0-3-3.87" strokeLinecap="round" strokeLinejoin="round" />
                      <path d="M16 3.13a4 4 0 0 1 0 7.75" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                    Usuarios registrados
                    <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300">
                      {members.length}
                    </span>
                  </button>
                  {/* Ultimo paso del flujo: repartir socios entre entrenadores. Solo propietario y
                      administrador (politica GymAdmin); recepcion registra pero no reparte. */}
                  {canAssignTrainers ? (
                    <button
                      type="button"
                      onClick={() => setRegistrationTab("assign")}
                      className={`flex items-center gap-2 border-b-2 py-3 text-sm font-semibold transition ${
                        registrationTab === "assign"
                          ? "border-emerald-500 text-emerald-600 dark:border-emerald-400 dark:text-emerald-400"
                          : "border-transparent text-gray-500 hover:border-gray-300 hover:text-gray-700 dark:text-gray-400 dark:hover:border-gray-600 dark:hover:text-gray-200"
                      }`}
                    >
                      <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                        <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" strokeLinecap="round" strokeLinejoin="round" />
                        <circle cx="9" cy="7" r="4" strokeLinecap="round" strokeLinejoin="round" />
                        <path d="m16 11 2 2 4-4" strokeLinecap="round" strokeLinejoin="round" />
                      </svg>
                      Asignar entrenadores
                    </button>
                  ) : null}
                </nav>
              </div>
            ) : null}

            {registrationTab === "assign" && canAssignTrainers ? (
              <TrainerAssignment
                members={members}
                trainers={gymTrainers}
                onAssignMembersToTrainer={handleAssignMembersToTrainer}
                onUnassignMemberTrainer={handleUnassignMemberTrainer}
              />
            ) : registrationTab === "form" && !isTrainer ? (
              <ClientForm
                onCreate={handleCreateMember}
                onUpdate={handleUpdateMember}
                onCancelEdit={handleCancelEditMember}
                onGoToProgress={
                  canSeeProgress
                    ? (memberId) => {
                        setSelectedMemberId(memberId);
                        setProfileSection("progress");
                        setRegistrationTab("list");
                        scrollToMemberProfile();
                      }
                    : undefined
                }
                editingMember={editingMember}
                plans={plans}
                members={members}
              />
            ) : (
              <div className="space-y-3">
                <div className="flex flex-col gap-1 sm:flex-row sm:items-center sm:justify-between">
                  {isTrainer ? (
                    <div>
                      <h2 className="flex items-center gap-2 text-lg font-semibold text-gray-950 dark:text-white">
                        Mis miembros asignados
                        <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-medium text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300">
                          {members.length}
                        </span>
                      </h2>
                      <p className="text-sm text-gray-500 dark:text-gray-400">Solo ves los miembros que administracion te asigno.</p>
                    </div>
                  ) : (
                    <div>
                      <h2 className="text-lg font-semibold text-gray-950 dark:text-white">Usuarios registrados</h2>
                      <p className="text-sm text-gray-500 dark:text-gray-400">Consulta completa de miembros con búsqueda, filtros y paginación.</p>
                    </div>
                  )}
                  {!isTrainer ? (
                    <button
                      type="button"
                      onClick={() => {
                        setEditingMemberId(null);
                        setRegistrationTab("form");
                      }}
                      className="inline-flex items-center gap-1.5 self-start rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-semibold text-white shadow-sm transition hover:bg-emerald-700 dark:bg-emerald-500 dark:hover:bg-emerald-600 sm:self-auto"
                    >
                      <svg viewBox="0 0 20 20" fill="currentColor" className="h-4 w-4" aria-hidden="true">
                        <path d="M10.75 4.75a.75.75 0 00-1.5 0v4.5h-4.5a.75.75 0 000 1.5h4.5v4.5a.75.75 0 001.5 0v-4.5h4.5a.75.75 0 000-1.5h-4.5v-4.5z" />
                      </svg>
                      Nuevo registro
                    </button>
                  ) : null}
                </div>
                {isTrainer && members.length === 0 ? (
                  <div className="rounded-2xl border border-sky-200 bg-sky-50 px-5 py-4 text-sm text-sky-800 dark:border-sky-900 dark:bg-sky-950/30 dark:text-sky-200">
                    Aun no tienes miembros asignados. Pide a administracion que te asigne.
                  </div>
                ) : (
                  <MembersTable
                    isLoading={isBackendSession && isWorkspaceLoading && members.length === 0}
                    members={members}
                    selectedMemberId={selectedMember?.memberId}
                    membershipFilter={membershipFilter}
                    onMembershipFilterChange={setMembershipFilter}
                    onSelectMember={(member) => {
                      setSelectedMemberId(member.memberId);
                      scrollToMemberProfile();
                    }}
                    onEditMember={!isTrainer ? handleEditMember : undefined}
                    onDeleteMember={!isTrainer ? handleDeleteMember : undefined}
                    trainerView={isTrainer}
                    // Al entrenador solo le llegan sus propios socios: la columna diria su nombre en cada fila.
                    showTrainer={!isTrainer}
                  />
                )}

                {/* El perfil del miembro: lo que antes eran las pestanas "Miembros" (fechas, dias
                    restantes, acceso a la app) y "Progreso" (mediciones, objetivos y notas), sobre
                    el mismo miembro elegido en la tabla de arriba. */}
                {profileSections.length > 0 && members.length > 0 ? (
                  <div ref={memberProfileRef} className="scroll-mt-6 space-y-4 pt-3">
                    {profileSections.length > 1 ? (
                      <nav className="flex flex-wrap gap-2" aria-label="Secciones del perfil del miembro">
                        {profileSections.map(([id, label]) => (
                          <button
                            key={id}
                            type="button"
                            onClick={() => setProfileSection(id)}
                            aria-pressed={activeProfileSection === id}
                            className={`rounded-xl px-4 py-2 text-sm font-semibold transition ${
                              activeProfileSection === id
                                ? "bg-emerald-500 text-white shadow-md shadow-emerald-500/20"
                                : "border border-gray-300 text-gray-600 hover:bg-gray-50 dark:border-gray-600 dark:text-gray-300 dark:hover:bg-gray-700"
                            }`}
                          >
                            {label}
                          </button>
                        ))}
                      </nav>
                    ) : null}

                    {activeProfileSection === "assessment" ? (
                      <MemberAssessment member={selectedMember} />
                    ) : activeProfileSection === "training" ? (
                      <MemberTrainingLog member={selectedMember} />
                    ) : activeProfileSection === "progress" ? (
                      <MemberProgress
                        member={selectedMember}
                        records={progressRecords}
                        goals={progressGoals}
                        notes={progressNotes}
                        canEdit={["owner", "admin", "trainer"].includes(currentUser.role)}
                        currentUser={currentUser}
                        onAddMeasurement={handleAddProgressMeasurement}
                        onAddGoal={handleAddProgressGoal}
                        onToggleGoal={handleToggleProgressGoal}
                        onAddNote={handleAddProgressNote}
                      />
                    ) : (
                      <MemberDetail
                        member={selectedMember}
                        canGrantAccess={isBackendSession}
                        onGrantAccess={handleGrantMemberAccess}
                        trainers={gymTrainers}
                        onChangeTrainer={
                          canAssignTrainers
                            ? (memberId, trainerId) => assignTrainer(trainerId, [memberId])
                            : undefined
                        }
                      />
                    )}
                  </div>
                ) : null}
              </div>
            )}
          </section>
        ) : null}

        {activeTab === "checkin" ? (
          <CheckInDashboard
            members={members}
            attendanceLogs={attendanceLogs}
            onCheckIn={handleCheckIn}
            onCheckOut={handleCheckOut}
            canReviewPayment={hasPermission(currentUser, "finance")}
            onReviewPayment={(memberId) => {
              const member = members.find((item) => item.memberId === memberId);
              setSelectedMemberId(memberId);
              setFinanceIntent({ action: "payment", memberName: member?.fullName || "" });
              setActiveTab("finance");
            }}
          />
        ) : null}

        {activeTab === "classes" ? (
          <ClassSchedule
            classes={classes}
            classCatalog={classCatalog}
            members={members}
            reservations={reservations}
            currentUser={currentUser}
            canManageClasses={canManageClasses}
            onCreateClassWithReservation={handleCreateClassWithReservation}
            onReserve={handleReserveClass}
            onCancelReservation={handleCancelReservation}
            onDeleteClass={handleDeleteClass}
            onSaveClassTemplate={handleSaveClassTemplate}
            onDeleteClassTemplate={handleDeleteClassTemplate}
          />
        ) : null}

        {activeTab === "inventory" ? (
          <InventoryDashboard
            products={products}
            canManageProducts={["owner", "admin"].includes(currentUser.role)}
            onSaveProduct={handleSaveProduct}
            onDeleteProduct={handleDeleteProduct}
            onUpdateStock={handleUpdateProductStock}
            onAdjustStock={handleAdjustProductStock}
          />
        ) : null}

        {activeTab === "machines" ? (
          <MachinesDashboard
            machines={machines}
            canManageMachines={canManageMachinesFor(currentUser)}
            onSaveMachine={handleSaveMachine}
            onUpdateMachineStatus={handleUpdateMachineStatus}
            onRetireMachine={handleRetireMachine}
          />
        ) : null}

        {activeTab === "exercises" ? (
          <ExerciseLibrary
            exercises={exercises}
            machines={machines}
            canAuthorExercises={canAuthorExercisesFor(currentUser)}
            // Solo propietario y administrador borran: la matriz 2.2 da al entrenador C L E sin la X.
            canDeleteExercises={canManageMachinesFor(currentUser)}
            presets={exercisePresets}
            onSaveExercise={handleSaveExercise}
            onDeleteExercise={handleDeleteExercise}
            onImportPresets={handleImportExercisePresets}
          />
        ) : null}

        {/*
          Se oculta en lugar de desmontarse. Montado condicionalmente, salir de la pestana borraba
          el borrador entero — dias, lineas, series, repeticiones y notas — sin aviso y sin vuelta
          atras, y la trampa esta dentro del propio flujo: a mitad de una rutina el entrenador
          necesita un ejercicio que no existe todavia, y crearlo solo se puede desde Ejercicios.
          Volvia a un formulario vacio despues de hasta ~150 interacciones. El componente no tiene
          ninguna suscripcion cara, asi que mantenerlo montado no cuesta nada.
        */}
        <div className={activeTab === "routines" ? "" : "hidden"}>
          <RoutineBuilder
            members={members}
            exercises={exercises}
            routines={routines}
            mealPlans={mealPlans}
            trainers={gymTrainers}
            currentUser={currentUser}
            canAssignRoutines={canAssignRoutinesFor(currentUser)}
            onSaveRoutine={handleSaveRoutine}
            onDeleteRoutine={handleDeleteRoutine}
            onSaveMealPlan={handleSaveMealPlan}
            onDeleteMealPlan={handleDeleteMealPlan}
          />
        </div>

        {activeTab === "operations" ? (
          <OperationsDashboard
            budgets={budgets}
            equipment={equipment}
            shifts={shifts}
            onUpdateBudget={handleUpdateBudget}
            onCreateEquipment={handleCreateEquipment}
            onUpdateEquipmentStatus={handleUpdateEquipmentStatus}
            onCreateShift={handleCreateShift}
          />
        ) : null}

        {activeTab === "setup" ? (
          <GymSetup
            gymProfile={gymProfile}
            plans={plans}
            onboarding={onboarding}
            onSaveGymProfile={handleSaveGymProfile}
            onUploadGymLogo={handleUploadGymLogo}
            onDeleteGymLogo={handleDeleteGymLogo}
            onCreatePlan={handleCreatePlan}
            onDeletePlan={handleDeletePlan}
          />
        ) : null}

        {activeTab === "access" ? (
          <AccessManagement
            users={users.filter((user) => user.gymId === currentUser.gymId)}
            currentUser={currentUser}
            onCreateUser={handleCreateUser}
            onToggleUser={handleToggleUser}
          />
        ) : null}
            </div>
          </div>
        </div>
      </div>
    </main>
  );
}
