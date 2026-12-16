const PAGE_SIZE = 50; // the API maximum

// Reads every page of a list endpoint. fetchPage gets { Page, PageSize }.
export async function loadAll(fetchPage) {
  const items = [];
  for (let page = 1; ; page++) {
    const result = await fetchPage({ Page: page, PageSize: PAGE_SIZE });
    items.push(...(result?.items || []));
    if (!result?.items?.length || items.length >= result.totalCount) return items;
  }
}
