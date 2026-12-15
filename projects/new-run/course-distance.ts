// A course is complete only after a measured crossing or a valid server receipt.
export function courseDistanceProgress(goalKm: number | null | undefined, measuredMetres: number | undefined, crossed: boolean) {
  if (goalKm == null || !Number.isFinite(goalKm) || goalKm <= 0) return null;
  const goalMetres = goalKm * 1000;
  if (crossed) return {distanceLabel: `${goalKm.toFixed(2)} km`, remainingLabel: '0 m', percent: 100};
  if (measuredMetres === undefined || !Number.isFinite(measuredMetres) || measuredMetres < 0) return null;
  // A measured threshold alone does not confirm a finish.
  if (measuredMetres >= goalMetres) {
    return {distanceLabel: '통과 확인 중', remainingLabel: '통과 확인 중', percent: 99};
  }

  const remaining = goalMetres - measuredMetres;
  const roundedKm = (measuredMetres / 1000).toFixed(2);
  let distanceLabel = `${roundedKm} km`;
  if (Number(roundedKm) >= goalKm) {
    const tenths = Math.floor(measuredMetres * 10) / 10;
    distanceLabel = `${tenths.toLocaleString('ko-KR', {maximumFractionDigits: 1})} m`;
  }
  let remainingLabel = `${(remaining / 1000).toFixed(2)} km`;
  if (remaining < 1) remainingLabel = '1 m 미만';
  else if (remaining < 10) remainingLabel = `${Math.ceil(remaining)} m`;
  return {distanceLabel, remainingLabel, percent: Math.min(99, Math.floor(measuredMetres / goalMetres * 100))};
}
