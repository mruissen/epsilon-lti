import type {
	LearningDomainOutcome,
	LearningDomainSubmission,
} from "~/api.generated"

/**
 * The learning domains that belong together: the one with columns, and the one for personal development.
 * Ordered from old to new.
 */
export const domainPairs = [
	["hbo-i-2018", "pd-2020-bsc"],
	["hbo-i-2023", "pdf-2024"],
]

/**
 * Find the learning domains that fit the newest submission.
 * Results come first, and work that isn't assessed yet counts through its criteria.
 * @param submissions
 * @param outcomes
 */
export const getNewestDomainPair = (
	submissions: LearningDomainSubmission[],
	outcomes: LearningDomainOutcome[]
): string[] | undefined => {
	const domainIds = new Map(outcomes.map((o) => [o.id, o.domain?.id]))
	const newestPairWith = (
		getOutcomeIds: (s: LearningDomainSubmission) => (number | undefined)[]
	): string[] | undefined => {
		let newest = -Infinity
		let index = -1

		for (const submission of submissions) {
			const submittedAt = new Date(submission.submittedAt!).getTime()
			const ids = getOutcomeIds(submission).map((id) => domainIds.get(id))
			const pair = domainPairs.findLastIndex((p) =>
				ids.some((id) => id && p.includes(id))
			)

			if (
				pair >= 0 &&
				(submittedAt > newest || (submittedAt === newest && pair > index))
			) {
				newest = submittedAt
				index = pair
			}
		}

		return domainPairs[index]
	}

	return (
		newestPairWith((s) => s.results?.map((r) => r.outcome?.id) ?? []) ??
		newestPairWith((s) => s.criteria?.map((c) => c.id) ?? [])
	)
}
