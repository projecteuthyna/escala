import type { Metadata } from 'next';
import { ComingSoon } from '../../site/ComingSoon';

export const metadata: Metadata = { title: 'News · Inside Escala' };

export default function NewsPage() {
  return (
    <ComingSoon name="News" title="The building’s news is coming here." ask="What would you like to see in News?">
      <p>Notices from management will appear here, along with reports on what’s before the Board, news from the committees, and events in the building.</p>
    </ComingSoon>
  );
}
