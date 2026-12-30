import type { Metadata } from 'next';
import { ComingSoon } from '../../site/ComingSoon';

export const metadata: Metadata = { title: 'News · Inside Escala' };

export default function NewsPage() {
  return <ComingSoon app="news" name="News" />;
}
