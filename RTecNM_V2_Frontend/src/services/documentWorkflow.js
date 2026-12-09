export async function loadProjectDocuments(client, projectId) {
  const documents = []
  let pageNumber = 1
  let totalPages
  do {
    const { data } = await client.get(`/v1/documents/project/${projectId}`, {
      params: { pageNumber, pageSize: 50 },
    })
    documents.push(...data.items)
    totalPages = data.totalPages
    pageNumber++
  } while (pageNumber <= totalPages)
  return documents
}
