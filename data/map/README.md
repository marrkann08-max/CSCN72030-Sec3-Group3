# Offline map context

`roads.geojson` is the existing set of 20 monitored road segments. It remains the telemetry/risk network.

`context-roads.geojson` contains 4,765 surrounding street segments from the City of Kitchener Roads service, downloaded 7 December 2026. It is a visual background only: no extra monitored roads, readings or risk scores are created. The app runs without map network requests or API keys. Muted streets have no telemetry; coloured segments show actual simulated risk levels, with textual labels in the list/details/legend.

Source: https://services1.arcgis.com/qAo1OsXi67t7XgmS/arcgis/rest/services/Roads/FeatureServer/0

Query: monitored network bounding box plus 0.008 degrees, EPSG:4326, spatial intersection, ROADSEGMENTID/STREET, 0.000025-degree display simplification, paginated by OBJECTID (2,000 records/page). This is street geometry, not an aerial or complete land-use basemap. Missing/invalid optional context falls back to the monitored road layer.
