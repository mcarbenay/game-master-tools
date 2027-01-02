const paths = {
  play: 'M8 5.5v13l11-6.5z',
  pause: 'M7 5h3.6v14H7zM13.4 5H17v14h-3.6z',
  stop: 'M6.5 6.5h11v11h-11z',
  star: 'M12 3l2.7 5.8 6.3.8-4.6 4.4 1.2 6.3L12 17.2l-5.6 3.1 1.2-6.3L3 9.6l6.3-.8z',
};

const strokes = {
  loop: 'M17 3l3 3-3 3M4 11V9a3 3 0 0 1 3-3h13M7 21l-3-3 3-3M20 13v2a3 3 0 0 1-3 3H4',
  settings: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 4.5v5M9 14.5v5',
  edit: 'M4 20h4L19 9l-4-4L4 16zM13 7l4 4',
  screen: 'M3 5h18v11H3zM9 20h6M12 16v4',
  add: 'M12 5v14M5 12h14',
  menu: 'M3 6h18M3 12h18M3 18h18',
  rules:
    'M12 5.3C9.3 3.3 5.3 3.3 2.7 4v16c2.7-.7 6.7-.7 9.3 1.3c2.7-2 6.7-2 9.3-1.3V4c-2.7-.7-6.7-.7-9.3 1.3zM12 5.3v16',
  timer: 'M12 6.7v6.6l4 2.7M12 2.5a9.5 9.5 0 1 0 0 19a9.5 9.5 0 1 0 0-19',
  die: 'M12 2l9 11-9 9-9-9zM12 2L8 14.5l4 2.5 4-2.5z',
  lock: 'M6 11h12v9H6zM8.5 11V7.5a3.5 3.5 0 0 1 7 0V11',
  mute: 'M4 9.5v5h3.5L12 18.5v-13L7.5 9.5zM16 9.5l5 5M21 9.5l-5 5',
};

export type IconName = keyof typeof paths | keyof typeof strokes;

export function Icon({ name }: { name: IconName }) {
  return (
    <svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">
      {name in paths ? (
        <path d={paths[name as keyof typeof paths]} fill="currentColor" />
      ) : (
        <path
          d={strokes[name as keyof typeof strokes]}
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      )}
    </svg>
  );
}
