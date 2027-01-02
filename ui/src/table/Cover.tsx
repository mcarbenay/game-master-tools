import { useState } from 'react';

/** The picture of a campaign, or green cloth when it has none. */
export function Cover({ address, className }: { address: string | null; className: string }) {
  const [broken, setBroken] = useState<string | null>(null);
  return (
    <span className={className} data-cloth={!address || address === broken} aria-hidden="true">
      {address && address !== broken && <img src={address} alt="" loading="lazy" onError={() => setBroken(address)} />}
    </span>
  );
}
