import { ReprocessSectionView } from "./ReprocessSectionView";
import { useReprocessActivities } from "./useReprocessActivities";

export function ReprocessSection() {
	const reprocess = useReprocessActivities();

	return <ReprocessSectionView running={reprocess.running} activityRows={reprocess.outcome?.activityRows ?? null} error={reprocess.failure === null ? null : `Reprocess failed: ${reprocess.failure}`} onRun={() => reprocess.run()} />;
}
