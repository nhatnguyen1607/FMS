const base = '/api/v1/auth';

export const ssoUrl = `${base}/sso`;

export type Session = {
  id: string;
  name: string;
  email: string | null;
  roles: string[];
  isDemo: boolean;
};

export type AuthOptions = { ssoEnabled: boolean; demoEnabled: boolean };

export async function getSession(signal?: AbortSignal): Promise<Session | null> {
  const response = await fetch(`${base}/me`, { signal, cache: 'no-store' });
  if (response.status === 401) return null;
  if (!response.ok) throw new Error('Could not load the session.');
  return response.json();
}

export async function getAuthOptions(signal?: AbortSignal): Promise<AuthOptions> {
  const response = await fetch(`${base}/options`, { signal, cache: 'no-store' });
  if (!response.ok) throw new Error('Could not load sign-in options.');
  return response.json();
}

export async function changeSession(action: 'demo' | 'logout') {
  const response = await fetch(`${base}/${action}`, { method: 'POST', headers: { 'X-FMS-Request': '1' } });
  if (!response.ok && !(action === 'logout' && response.status === 401)) throw new Error('Could not update the session.');
}
