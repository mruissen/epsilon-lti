/**
 * Describe an error for the user. Leaves out the query of a request, because it holds the id of a student.
 * @param error
 */
export const getErrorText = (error: unknown): string => {
	if (error instanceof Response) {
		const path = error.url ? new URL(error.url).pathname : "the server"
		return `Error ${error.status} from ${path}`
	}

	return error instanceof Error ? error.message : String(error)
}
