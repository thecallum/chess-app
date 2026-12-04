export const buildInviteLink = (origin: string, code: string) =>
  `${origin}/play/join/${encodeURIComponent(code)}`;
