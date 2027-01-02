import '../../design-system/index.css';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import './style.css';
import './master.css';

createRoot(document.getElementById('root')!).render(<App />);
