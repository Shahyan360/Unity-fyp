# Recovered Asset Store source evidence

Verified 22 October 2026. Local Unity `AssetOrigin` metadata identifies two
previously unmapped families present in the supporting candidate's packed report.
Their current official product pages agree with the local product IDs and
version 1.0.0 and list the Standard Unity Asset Store EULA.

| Imported family | Local metadata | Current authoritative product page |
| --- | --- | --- |
| Cute Magic — Stylized Low Poly Interior Pack - Free | productId 379394; packageVersion 1.0.0; uploadId 914482; publisher shown on current page: CM Cute Magic | [Product 379394](https://assetstore.unity.com/packages/3d/props/cute-magic-stylized-low-poly-interior-pack-free-379394) |
| Skyboxes for space free | productId 282836; packageVersion 1.0.0; uploadId 658402; publisher: AssetProviderForAll | [Product 282836](https://assetstore.unity.com/packages/2d/textures-materials/sky/skyboxes-for-space-free-282836) |

Local evidence includes `DOCUMENTATION.pdf.meta` under the Cute Magic package
and `Assets/AssetProviderForAll/skyboxes/1080 sky boxes/skybox (2)/cubemap.png.meta`.
No original geometry or texture pixels in these families were edited in this
continuation; their existing in-project import/material usage is retained.

Update, 28 December 2026: the "Skyboxes for space free" files were removed
from the project (`Assets/ThirdParty/Skyboxes`). The home and Rome skies are now
drawn by the project's own shader (`Assets/Resources/Shaders/LumenSky.shader`).

This recovers source and stated license evidence. It does not recreate the
original acquisition receipt, establish account/seat entitlement, prove which
historical terms were accepted, or certify public redistribution. Review the
linked applicable agreement and the project's acquisition records before a
public release. A Free product label is not a standalone redistribution license.
The final cached build has no detailed packed-asset rows; the prior candidate's
inventory is supporting evidence only.
