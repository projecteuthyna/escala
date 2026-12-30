// The glyph beside a story in the list, by the name the service has for it.

import type { ReactElement } from 'react';
import {
  IconBell, IconCalendar, IconCar, IconClock, IconConciergeBell, IconKey, IconLandmark, IconMail, IconNewspaper, IconPackage, IconTriangleAlert, IconUser, IconUsers, IconWine, IconWrench,
} from '../../../design/components/Icons.jsx';
import { IconStairs, IconTrash } from '../../site/Icons';

const GLYPHS: Readonly<Record<string, (props: { size?: number }) => ReactElement>> = {
  bell: IconBell, calendar: IconCalendar, car: IconCar, clock: IconClock, concierge: IconConciergeBell, key: IconKey, landmark: IconLandmark, mail: IconMail, newspaper: IconNewspaper,
  package: IconPackage, person: IconUser, people: IconUsers, stairs: IconStairs, trash: IconTrash, warning: IconTriangleAlert, wine: IconWine, wrench: IconWrench,
};

export function StoryGlyph({ name }: { name: string }) {
  const Glyph = GLYPHS[name] ?? IconMail;
  return <Glyph size={22} />;
}
