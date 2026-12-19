# ADR 0023 Rupee-only pricing

Accepted.

ESTI prices, imports and reports in Indian rupees only. Screens, Excel summaries, PDF totals and project reports show the rupee symbol (₹). Workbooks, CSV and JSON exchange files keep the stored currency code `INR`, so existing files and integrations do not change format.

`EstimatePricing.Calculate` rejects any other pricing-policy currency, schedule-of-rates import rejects any currency other than INR, and a pinned rate in another currency still blocks approval. The pricing editor shows the currency as read-only and the import page no longer asks for one. Existing workbooks that stored another currency code must be corrected before they can be priced.
