import type { CompareResponse, DayResponse, Group, NowResponse } from './types';

const BASE = '/api/dashboard';

async function get<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(BASE + path, { signal, headers: { Accept: 'application/json' } });
  if (!response.ok) {
    const text = await response.text().catch(() => '');
    throw new Error(text || `Помилка ${response.status}`);
  }
  return (await response.json()) as T;
}

export const api = {
  groups: (signal?: AbortSignal) => get<Group[]>('/groups', signal),
  now: (dsoId: number, signal?: AbortSignal) => get<NowResponse>(`/now?dsoId=${dsoId}`, signal),
  day: (groupId: number, date: string, signal?: AbortSignal) =>
    get<DayResponse>(`/groups/${groupId}/days/${date}`, signal),
  compare: (groupIds: number[], from: string, to: string, signal?: AbortSignal) =>
    get<CompareResponse>(`/compare?groupIds=${groupIds.join(',')}&from=${from}&to=${to}`, signal),
};
