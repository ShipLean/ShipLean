import type { MemberDto } from '@shiplean/core/api/projects';

export interface MemberSuggestion {
  memberId: string;
  why: 'Surname matches' | 'Email matches';
}

const words = (text: string) =>
  text
    .toLowerCase()
    .split(/[^\p{L}\p{N}]+/u)
    .filter((w) => w.length > 0);

// One member to highlight for a name kept as text: the only one whose surname is one of the name's words, else the only
// one whose email local part holds a whole word of the name. Two or more candidates, or none, suggest nothing. It is
// never applied on its own.
export function suggestMember(name: string, members: MemberDto[]): MemberSuggestion | null {
  const parts = words(name);
  const bySurname = members.filter((m) => {
    const surname = words(m.user.name).at(-1);
    return surname !== undefined && surname.length > 1 && parts.includes(surname);
  });
  if (bySurname.length === 1) return { memberId: bySurname[0].user.id, why: 'Surname matches' };
  if (bySurname.length > 1) return null;
  const byEmail = members.filter((m) => {
    const local = words(m.email.split('@')[0]);
    return parts.some((part) => part.length > 1 && local.includes(part));
  });
  return byEmail.length === 1 ? { memberId: byEmail[0].user.id, why: 'Email matches' } : null;
}
