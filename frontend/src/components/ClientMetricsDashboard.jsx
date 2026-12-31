import { useEffect, useMemo, useState } from "react";
import { fetchClientMetrics } from "../clientApi.js";
import { formatDate, formatDayLabel, todayIso } from "../dates.js";
import { AlertIcon, CheckIcon } from "./icons.jsx";

/**
 * Panel de métricas y rendimiento del socio.
 *
 * Muestra el estado del socio con:
 * - KPIs clave: peso corporal (actual y evolución), días entrenados, tiempo promedio (en minutos) y adherencia.
 * - Gráfico de tendencia de peso corporal.
 * - Desglose día por día: si entrenó, cuánto demoró (en minutos), y si cada ejercicio quedó completo o incompleto.
 * - Gráfico de barras de series completadas por día.
 */
export default function ClientMetricsDashboard({ memberId }) {
  const [windowDays, setWindowDays] = useState(30);
  const [metrics, setMetrics] = useState(null);
  const [selectedDate, setSelectedDate] = useState(null);
  const [statusFilter, setStatusFilter] = useState("todos");
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let cancelled = false;
    setIsLoading(true);
    setError("");

    fetchClientMetrics(windowDays).then((result) => {
      if (cancelled) return;
      setIsLoading(false);
      if (result.ok) {
        setMetrics(result.metrics);
        // Preseleccionar el día más reciente con actividad o el primer día
        if (result.metrics?.days?.length > 0) {
          const firstWithActivity = result.metrics.days.find((d) => d.totalCompletedSets > 0);
          setSelectedDate(firstWithActivity ? firstWithActivity.date : result.metrics.days[0].date);
        }
      } else {
        setError(result.message || "No se pudieron cargar las métricas.");
      }
    });

    return () => {
      cancelled = true;
    };
  }, [memberId, windowDays]);

  const days = metrics?.days || [];

  const filteredDays = useMemo(() => {
    if (statusFilter === "todos") return days;
    return days.filter((d) => d.status.toLowerCase() === statusFilter.toLowerCase());
  }, [days, statusFilter]);

  const activeDay = useMemo(() => {
    if (!selectedDate) return days[0] || null;
    return days.find((d) => d.date === selectedDate) || days[0] || null;
  }, [days, selectedDate]);

  const weightDiff = useMemo(() => {
    if (!metrics?.currentWeightKg || !metrics?.initialWeightKg) return null;
    const diff = Number((metrics.currentWeightKg - metrics.initialWeightKg).toFixed(1));
    return diff;
  }, [metrics]);

  if (isLoading) {
    return (
      <div className="mt-5 space-y-4 animate-pulse" role="status" aria-label="Cargando tus métricas">
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 sm:gap-4">
          <div className="h-28 rounded-2xl bg-slate-200 dark:bg-slate-800" />
          <div className="h-28 rounded-2xl bg-slate-200 dark:bg-slate-800" />
          <div className="h-28 rounded-2xl bg-slate-200 dark:bg-slate-800" />
          <div className="h-28 rounded-2xl bg-slate-200 dark:bg-slate-800" />
        </div>
        <div className="h-56 rounded-2xl bg-slate-200 dark:bg-slate-800" />
        <div className="h-64 rounded-2xl bg-slate-200 dark:bg-slate-800" />
      </div>
    );
  }

  if (error) {
    return (
      <div className="mt-5 rounded-2xl border border-rose-200 bg-rose-50 p-5 text-sm text-rose-700 dark:border-rose-900/60 dark:bg-rose-950/40 dark:text-rose-200">
        {error}
      </div>
    );
  }

  return (
    <div className="mt-5 space-y-6">
      {/* Selector de ventana de tiempo */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-lg font-bold sm:text-xl">Mi Rendimiento</h1>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            Seguimiento de entrenamientos, cumplimiento y peso corporal.
          </p>
        </div>

        <div className="inline-flex rounded-xl border border-slate-200 bg-white p-1 text-xs font-semibold shadow-sm dark:border-slate-800 dark:bg-slate-900">
          {[
            [14, "14 días"],
            [30, "30 días"],
            [60, "60 días"],
          ].map(([val, label]) => (
            <button
              key={val}
              type="button"
              onClick={() => setWindowDays(val)}
              className={`rounded-lg px-3 py-1.5 transition ${
                windowDays === val
                  ? "bg-emerald-600 text-white shadow-sm"
                  : "text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white"
              }`}
            >
              {label}
            </button>
          ))}
        </div>
      </div>

      {/* Tarjetas KPI principales */}
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 sm:gap-4">
        {/* KPI: Peso corporal */}
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400">Peso corporal</p>
          <p className="mt-2 text-2xl font-black text-slate-900 dark:text-white sm:text-3xl">
            {metrics?.currentWeightKg ? `${metrics.currentWeightKg} kg` : "—"}
          </p>
          <div className="mt-1 flex items-center gap-1.5 text-xs">
            {weightDiff !== null && weightDiff !== 0 ? (
              <span
                className={`font-bold ${
                  weightDiff < 0 ? "text-emerald-600 dark:text-emerald-400" : "text-sky-600 dark:text-sky-400"
                }`}
              >
                {weightDiff > 0 ? `+${weightDiff}` : weightDiff} kg
              </span>
            ) : null}
            <span className="text-slate-400">
              {weightDiff !== null && weightDiff !== 0 ? "desde inicio" : "último registro"}
            </span>
          </div>
        </div>

        {/* KPI: Días entrenados */}
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400">Días entrenados</p>
          <p className="mt-2 text-2xl font-black text-slate-900 dark:text-white sm:text-3xl">
            {metrics?.totalDaysTrained ?? 0}
          </p>
          <p className="mt-1 text-xs text-slate-400">en {windowDays} días</p>
        </div>

        {/* KPI: Tiempo promedio por sesión (SOLO MINUTOS) */}
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400">Tiempo promedio</p>
          <p className="mt-2 text-2xl font-black text-slate-900 dark:text-white sm:text-3xl">
            {metrics?.averageDurationMinutes ? `${metrics.averageDurationMinutes} min` : "—"}
          </p>
          <p className="mt-1 text-xs text-slate-400">por sesión de entreno</p>
        </div>

        {/* KPI: Adherencia / cumplimiento */}
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <p className="text-[11px] font-bold uppercase tracking-wider text-slate-400">Adherencia</p>
          <p className="mt-2 text-2xl font-black text-slate-900 dark:text-white sm:text-3xl">
            {metrics?.adherencePercent ?? 0}%
          </p>
          <p className="mt-1 text-xs text-slate-400">series completadas</p>
        </div>
      </div>

      {/* Gráfico de evolución de peso corporal */}
      <WeightTrendCard weightHistory={metrics?.weightHistory || []} currentWeight={metrics?.currentWeightKg} />

      {/* Sección principal: Consulta y estado de ejercicios por día */}
      <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <div>
            <h2 className="text-base font-bold sm:text-lg">Registro diario de entrenamientos</h2>
            <p className="text-xs text-slate-500 dark:text-slate-400">
              Selecciona un día para ver si completaste o dejaste incompleto cada ejercicio y el tiempo demorado.
            </p>
          </div>

          {/* Filtro de estado */}
          <div className="flex flex-wrap gap-1.5" role="group" aria-label="Filtrar por estado">
            {[
              ["todos", "Todos"],
              ["completo", "Completos"],
              ["incompleto", "Incompletos"],
              ["no realizado", "Sin entreno"],
            ].map(([val, label]) => (
              <button
                key={val}
                type="button"
                onClick={() => setStatusFilter(val)}
                className={`rounded-lg px-2.5 py-1 text-xs font-semibold transition ${
                  statusFilter === val
                    ? "bg-slate-900 text-white dark:bg-white dark:text-slate-900"
                    : "bg-slate-100 text-slate-600 hover:bg-slate-200 dark:bg-slate-800 dark:text-slate-300"
                }`}
              >
                {label}
              </button>
            ))}
          </div>
        </div>

        {/* Tira horizontal / selector de días */}
        <div className="mt-4 flex gap-2 overflow-x-auto pb-2 pt-1 scrollbar-thin">
          {filteredDays.length === 0 ? (
            <p className="py-4 text-xs text-slate-400">No hay días con este filtro.</p>
          ) : (
            filteredDays.map((d) => {
              const isSelected = activeDay?.date === d.date;
              const isToday = d.date === todayIso();

              let badgeStyle = "border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900";
              let dotColor = "bg-slate-400";

              if (d.status === "Completo") {
                badgeStyle = isSelected
                  ? "border-emerald-600 bg-emerald-50 text-emerald-900 dark:border-emerald-500 dark:bg-emerald-950/60 dark:text-emerald-100"
                  : "border-emerald-300 bg-emerald-50/50 hover:border-emerald-400 dark:border-emerald-800 dark:bg-emerald-950/20";
                dotColor = "bg-emerald-500";
              } else if (d.status === "Incompleto") {
                badgeStyle = isSelected
                  ? "border-amber-600 bg-amber-50 text-amber-900 dark:border-amber-500 dark:bg-amber-950/60 dark:text-amber-100"
                  : "border-amber-300 bg-amber-50/50 hover:border-amber-400 dark:border-amber-800 dark:bg-amber-950/20";
                dotColor = "bg-amber-500";
              } else if (isSelected) {
                badgeStyle = "border-slate-400 bg-slate-100 dark:border-slate-600 dark:bg-slate-800";
              }

              return (
                <button
                  key={d.date}
                  type="button"
                  onClick={() => setSelectedDate(d.date)}
                  className={`flex min-w-[94px] shrink-0 flex-col items-center rounded-xl border p-2.5 text-center transition active:scale-95 ${badgeStyle}`}
                >
                  <span className="text-[10px] font-bold uppercase tracking-wider text-slate-400">
                    {isToday ? "Hoy" : formatDayLabel(d.date).split(" ")[0]}
                  </span>
                  <span className="mt-0.5 text-sm font-black">
                    {d.date.slice(8, 10)}/{d.date.slice(5, 7)}
                  </span>
                  <div className="mt-1 flex items-center gap-1">
                    <span className={`h-1.5 w-1.5 rounded-full ${dotColor}`} />
                    <span className="text-[10px] font-semibold text-slate-500 dark:text-slate-400">
                      {d.status === "Completo"
                        ? "100%"
                        : d.totalCompletedSets > 0
                          ? `${d.totalCompletedSets} ${d.totalCompletedSets === 1 ? "serie" : "series"}`
                          : "—"}
                    </span>
                  </div>
                </button>
              );
            })
          )}
        </div>

        {/* Tarjeta de detalle del día seleccionado */}
        {activeDay ? (
          <div className="mt-5 rounded-2xl border border-slate-200 bg-slate-50/70 p-4 sm:p-5 dark:border-slate-800 dark:bg-slate-800/40">
            <div className="flex flex-wrap items-start justify-between gap-3 border-b border-slate-200 pb-4 dark:border-slate-700/80">
              <div>
                <div className="flex items-center gap-2">
                  <h3 className="text-base font-bold sm:text-lg">
                    {formatDayLabel(activeDay.date)}
                  </h3>
                  <DayStatusBadge status={activeDay.status} />
                </div>
                <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                  {formatDate(activeDay.date)} · {activeDay.totalCompletedSets} de {activeDay.totalAssignedSets} series realizadas
                </p>
              </div>

              {/* Métrica de tiempo demorado en la sesión (SOLO MINUTOS) */}
              <div className="rounded-xl border border-slate-200 bg-white px-3.5 py-2 text-right shadow-sm dark:border-slate-700 dark:bg-slate-900">
                <p className="text-[10px] font-bold uppercase tracking-wider text-slate-400">Tiempo demorado</p>
                <p className="text-base font-black text-slate-900 dark:text-white sm:text-lg">
                  {activeDay.durationMinutes ? `${activeDay.durationMinutes} min` : "Sin tiempo registrado"}
                </p>
              </div>
            </div>

            {/* Desglose de ejercicios de ese día */}
            <div className="mt-4">
              <p className="text-xs font-bold uppercase tracking-wide text-slate-400">
                Ejercicios ({activeDay.exercises.length})
              </p>

              {activeDay.exercises.length === 0 ? (
                <p className="mt-3 text-sm text-slate-400">No hubo ejercicios programados para este día.</p>
              ) : (
                <ul className="mt-2.5 space-y-2">
                  {activeDay.exercises.map((ex, index) => (
                    <li
                      key={`${ex.exerciseId}-${index}`}
                      className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200/80 bg-white p-3 shadow-xs dark:border-slate-700/70 dark:bg-slate-900"
                    >
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-2">
                          <p className="truncate text-sm font-semibold">{ex.exerciseName}</p>
                          {ex.primaryMuscleGroup ? (
                            <span className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold text-slate-500 dark:bg-slate-800 dark:text-slate-400">
                              {ex.primaryMuscleGroup}
                            </span>
                          ) : null}
                        </div>
                        <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                          {ex.completedSets} de {ex.assignedSets} series
                          {ex.maxWeightKg ? ` · Carga máx: ${ex.maxWeightKg} kg` : ""}
                        </p>
                      </div>

                      <ExerciseStatusBadge status={ex.status} completed={ex.completedSets} assigned={ex.assignedSets} />
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>
        ) : null}
      </section>

      {/* Gráfico de barras de series completadas por día */}
      <ActivityBarChart days={days.slice(0, 14).reverse()} />
    </div>
  );
}

function DayStatusBadge({ status }) {
  if (status === "Completo") {
    return (
      <span className="inline-flex items-center gap-1 rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-bold text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300">
        <CheckIcon className="h-3 w-3" />
        Completo
      </span>
    );
  }
  if (status === "Incompleto") {
    return (
      <span className="inline-flex items-center gap-1 rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-bold text-amber-700 dark:bg-amber-950/60 dark:text-amber-300">
        <AlertIcon className="h-3 w-3" />
        Incompleto
      </span>
    );
  }
  return (
    <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-bold text-slate-600 dark:bg-slate-800 dark:text-slate-400">
      Sin entreno
    </span>
  );
}

function ExerciseStatusBadge({ status, completed, assigned }) {
  if (status === "Completo") {
    return (
      <span className="rounded-lg bg-emerald-100 px-2.5 py-1 text-xs font-bold text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300">
        Completo ({completed}/{assigned})
      </span>
    );
  }
  if (status === "Incompleto") {
    return (
      <span className="rounded-lg bg-amber-100 px-2.5 py-1 text-xs font-bold text-amber-700 dark:bg-amber-950/60 dark:text-amber-300">
        Incompleto ({completed}/{assigned})
      </span>
    );
  }
  return (
    <span className="rounded-lg bg-slate-100 px-2.5 py-1 text-xs font-semibold text-slate-500 dark:bg-slate-800 dark:text-slate-400">
      No realizado (0/{assigned})
    </span>
  );
}

/** Gráfico de tendencia de peso corporal */
function WeightTrendCard({ weightHistory, currentWeight }) {
  const points = weightHistory || [];

  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <div>
          <h2 className="text-base font-bold sm:text-lg">Evolución del peso corporal</h2>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            Historial de pesajes registrados en el gimnasio.
          </p>
        </div>
        {currentWeight ? (
          <p className="text-sm font-black text-emerald-600 dark:text-emerald-400">
            {currentWeight} kg <span className="text-xs font-normal text-slate-400">actual</span>
          </p>
        ) : null}
      </div>

      {points.length < 2 ? (
        <div className="mt-4 flex h-36 items-center justify-center rounded-2xl bg-slate-50 px-4 text-center text-xs text-slate-400 dark:bg-slate-800/40">
          {points.length === 1
            ? `Hay 1 registro de ${points[0].weightKg} kg el ${formatDate(points[0].date)}. La curva aparecerá con más pesajes.`
            : "Todavía no hay pesajes registrados. Tu entrenador los apuntará en tu seguimiento."}
        </div>
      ) : (
        <WeightSvgChart points={points} />
      )}
    </section>
  );
}

function WeightSvgChart({ points }) {
  const width = 600;
  const height = 150;
  const plotTop = 20;
  const plotBottom = height - 25;

  const weights = points.map((p) => Number(p.weightKg));
  const min = Math.min(...weights);
  const max = Math.max(...weights);
  const range = Math.max(max - min, 1);

  const coordinates = points.map((point, index) => ({
    x: 35 + index * ((width - 70) / (points.length - 1)),
    y: plotTop + ((max - Number(point.weightKg)) / range) * (plotBottom - plotTop),
    point,
  }));

  const polylinePoints = coordinates.map((c) => `${c.x},${c.y}`).join(" ");

  return (
    <div className="mt-4 overflow-hidden rounded-2xl bg-slate-50 p-3 dark:bg-slate-800/40">
      <svg viewBox={`0 0 ${width} ${height}`} className="h-36 w-full text-emerald-500" role="img" aria-label="Evolución de peso">
        {[plotTop, (plotTop + plotBottom) / 2, plotBottom].map((y) => (
          <line key={y} x1="20" x2={width - 20} y1={y} y2={y} stroke="currentColor" strokeOpacity=".12" />
        ))}

        <polyline
          points={polylinePoints}
          fill="none"
          stroke="currentColor"
          strokeWidth="3.5"
          strokeLinecap="round"
          strokeLinejoin="round"
        />

        {coordinates.map(({ x, y, point }, i) => (
          <g key={i}>
            <circle cx={x} cy={y} r="5" fill="currentColor" />
            <text x={x} y={y - 8} textAnchor="middle" className="text-[10px] font-bold fill-slate-700 dark:fill-slate-200">
              {point.weightKg}k
            </text>
            <text x={x} y={height - 6} textAnchor="middle" className="text-[9px] fill-slate-400">
              {point.date.slice(8, 10)}/{point.date.slice(5, 7)}
            </text>
          </g>
        ))}
      </svg>
    </div>
  );
}

/** Gráfico de barras de series completadas por día */
function ActivityBarChart({ days }) {
  if (!days || days.length === 0) return null;

  const maxSets = Math.max(...days.map((d) => d.totalCompletedSets), 10);

  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <h2 className="text-base font-bold sm:text-lg">Volumen de series recientes</h2>
      <p className="text-xs text-slate-500 dark:text-slate-400">
        Cantidad de series completadas en las últimas jornadas.
      </p>

      <div className="mt-4 flex h-36 items-end gap-2 overflow-x-auto pb-2 pt-4">
        {days.map((d) => {
          const heightPercent = Math.min(100, Math.round((d.totalCompletedSets / maxSets) * 100));
          const hasSets = d.totalCompletedSets > 0;

          return (
            <div key={d.date} className="flex min-w-[36px] flex-1 flex-col items-center gap-1.5">
              <span className="text-[10px] font-bold text-slate-500 dark:text-slate-400">
                {hasSets ? d.totalCompletedSets : ""}
              </span>
              <div className="h-24 w-full flex items-end justify-center rounded-lg bg-slate-100 p-1 dark:bg-slate-800">
                <div
                  className={`w-full rounded-md transition-all duration-500 ${
                    d.status === "Completo"
                      ? "bg-emerald-500"
                      : hasSets
                      ? "bg-amber-500"
                      : "bg-transparent"
                  }`}
                  style={{ height: `${Math.max(hasSets ? 12 : 0, heightPercent)}%` }}
                />
              </div>
              <span className="text-[9px] font-semibold text-slate-400">
                {d.date.slice(8, 10)}/{d.date.slice(5, 7)}
              </span>
            </div>
          );
        })}
      </div>
    </section>
  );
}
