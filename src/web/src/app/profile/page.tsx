import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { readProfile } from '../../server/api';
import { forMembers } from '../../site/members';
import { ProfileForm } from '../../site/ProfileForm';

export const metadata: Metadata = { title: 'Profile · Inside Escala' };

// A member's own: their name, and what the directory shows of them.
export default async function ProfilePage() {
  return forMembers('/profile', 'your profile', (me) => me.directory, async () => {
    const profile = await readProfile();
    if (!profile) notFound();
    return <ProfileForm arrived={profile} />;
  });
}
