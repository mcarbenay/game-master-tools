import type { TokenState } from './types';

/** By the id of the common states. The paths are lines, on a square of 24. */
const drawings: Record<string, { color: string; path: string }> = {
  blessed: {
    color: '#ffe08a',
    path: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M19 5l-2 2M7 17l-2 2',
  },
  protected: { color: '#6fb6ff', path: 'M12 3l7 3v5c0 5-3 8-7 10-4-2-7-5-7-10V6z' },
  strong: { color: '#a5e06f', path: 'M12 21V5M5 11l7-7 7 7M7 18l5-5 5 5' },
  fast: { color: '#5fe0c0', path: 'M5 5l7 7-7 7M12 5l7 7-7 7' },
  invisible: { color: '#d5d3ea', path: 'M5 20V11a7 7 0 0 1 14 0v9l-3.500-3-3.500 3-3.500-3zM10 10v1M14 10v1' },
  poisoned: { color: '#7fc35a', path: 'M12 3c4 5 6 8 6 11a6 6 0 0 1-12 0c0-3 2-6 6-11z' },
  burning: { color: '#ff6a4d', path: 'M12 3c1 4 5 5.500 5 10.500a5 5 0 0 1-10 0c0-2 1-3.500 2-4.500 0 2 1 3 2 3 .5-3-.5-5 1-9z' },
  bleeding: { color: '#f2848f', path: 'M8 3c2.500 3 4 5 4 7a4 4 0 0 1-8 0c0-2 1.500-4 4-7zM17 12c1.800 2.200 3 3.800 3 5.500a3 3 0 0 1-6 0c0-1.700 1.200-3.300 3-5.500z' },
  stunned: { color: '#f0c64a', path: 'M12 3l2.600 6 6.400.6-4.900 4.300 1.500 6.300L12 16.800l-5.600 3.400 1.500-6.300L3 9.600 9.400 9z' },
  prone: { color: '#e58a5a', path: 'M12 4v13M6 11.500l6 6 6-6M5 21h14' },
  held: { color: '#c9a27a', path: 'M6 11h12v9H6zM8.500 11V7.500a3.500 3.500 0 0 1 7 0V11' },
  slow: { color: '#9fb4d8', path: 'M6 3h12M6 21h12M7 3c0 5 5 6 5 9s-5 4-5 9M17 3c0 5-5 6-5 9s5 4 5 9' },
  blind: { color: '#b9b4c9', path: 'M2 12c3-5 6.500-7 10-7s7 2 10 7c-3 5-6.500 7-10 7s-7-2-10-7zM4 20L20 4' },
  afraid: { color: '#c79af0', path: 'M12 3v11M12 19v1.500' },
  bewitched: { color: '#f08ad2', path: 'M12 12a2 2 0 0 1 2 2c0 2-2 3-4 3a5 5 0 0 1-5-5c0-4 3-7 7-7s8 3 8 8-3 8-6 8' },
  unconscious: { color: '#8f9ad0', path: 'M4 5h7l-7 8h7M14 12h6l-6 7h6' },
};

/** One made up by the game master has no path: its first letter stands for it. */
export const drawingOf = ({ id, good }: TokenState): { color: string; path?: string } =>
  drawings[id] ?? { color: good ? '#7fe0a8' : '#ff9d8f' };
