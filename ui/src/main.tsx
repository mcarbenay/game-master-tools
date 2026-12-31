import '@fontsource/atkinson-hyperlegible-next/400.css';
import '@fontsource/atkinson-hyperlegible-next/600.css';
import { createRoot } from 'react-dom/client';
import { AmbianceScreen } from './ambiance/AmbianceScreen';
import './style.css';

createRoot(document.getElementById('root')!).render(<AmbianceScreen />);
