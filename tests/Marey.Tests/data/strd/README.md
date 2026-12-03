# NIST StRD, nonlinear regression

The 21 problems of the Statistical Reference Datasets for nonlinear least squares, as NIST
publishes them at https://www.itl.nist.gov/div898/strd/nls/nls_main.shtml, unchanged but for
their CRLF line endings, which the repository stores as LF. Fetched 2026-12-03 from
`https://www.itl.nist.gov/div898/strd/nls/data/LINKS/DATA/<Name>.dat`.

They are a work of the US government and not subject to copyright in the United States. They are
test data only and are not shipped in any package.

`UncertaintyCurveTests.fs` reads them: each file's two start points, its certified parameters,
their standard deviations and the residual sum of squares, and its data.
