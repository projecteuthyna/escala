import type { Metadata } from 'next';
import { notFound } from 'next/navigation';
import { readProfile } from '../../server/api';
import { PROFILE, forMembers } from '../../site/members';
import { ProfileForm } from '../../site/ProfileForm';

export const metadata: Metadata = { title: 'Profile · Inside Escala' };

// A member's own: their name, and what neighbors see of them.
export default async function ProfilePage() {
  return forMembers('/profile', PROFILE, (me) => me.messages, async () => {
    const profile = await readProfile();
    if (!profile) notFound();
    return <ProfileForm arrived={profile} />;
  });
}
