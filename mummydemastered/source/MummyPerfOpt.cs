using System;
using System.Collections.Generic;
using UnityEngine;
using CreativeSpore.SmartColliders;

public static class MummyPerfOpt
{
    private static readonly RaycastHit2D[] s_rayHits = new RaycastHit2D[32];
    private static readonly Dictionary<int, MummyPatrolBehaviour> s_patrolCache = new Dictionary<int, MummyPatrolBehaviour>(128);
    private static int s_patrolCount;
    private static Camera s_cachedCam;
    private static bool s_camValid;
    private static float s_camX, s_camY;

    public static void OnSceneUnloaded()
    {
        s_patrolCache.Clear();
        s_cachedCam = null;
        s_camValid = false;
    }

    public static void OnSceneLoaded()
    {
        s_patrolCache.Clear();
        s_cachedCam = Camera.main;
        s_camValid = false;
        RefreshCameraPos();

        // 1. Prune empty Depth-only ParallaxCameras that have 0 Renderers on their culling layers.
        Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>();
        int usedLayers = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r != null) usedLayers |= (1 << r.gameObject.layer);
        }
        Camera[] cams = UnityEngine.Object.FindObjectsOfType<Camera>();
        int prunedCams = 0, totalParallax = 0;
        for (int i = 0; i < cams.Length; i++)
        {
            Camera c = cams[i];
            if (c == null || !c.enabled) continue;
            string nm = c.name;
            if (nm != null && nm.StartsWith("ParallaxCamera"))
            {
                totalParallax++;
                if (c.clearFlags == CameraClearFlags.Depth && (c.cullingMask & usedLayers) == 0)
                {
                    c.enabled = false;
                    prunedCams++;
                }
            }
        }

        // 2. Cull off-screen Animator transform writes on non-Player, non-Boss objects (keeps state machines intact).
        Animator[] anims = UnityEngine.Object.FindObjectsOfType<Animator>();
        int culledAnims = 0;
        for (int i = 0; i < anims.Length; i++)
        {
            Animator a = anims[i];
            if (a == null || a.cullingMode != AnimatorCullingMode.AlwaysAnimate) continue;
            if (a.GetComponent<Player>() != null || a.GetComponent<BossBase>() != null) continue;
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            culledAnims++;
        }

        if (prunedCams > 0 || culledAnims > 0)
            Debug.Log("[mummy/opt] pruned " + prunedCams + "/" + totalParallax + " empty ParallaxCameras, culled " + culledAnims + "/" + anims.Length + " Animators");
    }

    public static void RefreshCameraPos()
    {
        if (s_cachedCam == null)
            s_cachedCam = Camera.main;
        if (s_cachedCam != null)
        {
            Vector3 p = s_cachedCam.transform.position;
            s_camX = p.x;
            s_camY = p.y;
            s_camValid = true;
        }
        else
        {
            s_camValid = false;
        }
    }

    public static void PatrolOnEnable()
    {
        s_patrolCount++;
    }

    public static void PatrolOnDisable()
    {
        if (s_patrolCount > 0) s_patrolCount--;
    }

    public static void NoopDraw2(Vector3 a, Vector3 b) { }
    public static void NoopDraw3(Vector3 a, Vector3 b, Color c) { }
    public static void NoopDraw4(Vector3 a, Vector3 b, Color c, float d) { }

    public static bool IsFarOffScreen(Component self, float maxDx, float maxDy)
    {
        if (!s_camValid)
        {
            RefreshCameraPos();
            if (!s_camValid) return false;
        }
        Vector3 p = self.transform.position;
        float dx = p.x - s_camX;
        if (dx < 0f) dx = -dx;
        if (dx > maxDx) return true;
        float dy = p.y - s_camY;
        if (dy < 0f) dy = -dy;
        return dy > maxDy;
    }

    public static bool CanSkipOffscreenCollider(Component self, Vector3 prevPos, int movingPlatformCount)
    {
        if (movingPlatformCount > 0) return false;
        if (!s_camValid)
        {
            RefreshCameraPos();
            if (!s_camValid) return false;
        }
        Vector3 p = self.transform.position;
        float dx = p.x - s_camX;
        if (dx < 0f) dx = -dx;
        float dy = p.y - s_camY;
        if (dy < 0f) dy = -dy;
        if (dx <= 18f && dy <= 13f) return false;
        float mdx = p.x - prevPos.x;
        float mdy = p.y - prevPos.y;
        return (mdx * mdx + mdy * mdy) < 1e-8f;
    }

    public static void ClearContacts(IList<bool> contacts)
    {
        if (contacts == null) return;
        for (int i = 0, n = contacts.Count; i < n; i++)
            contacts[i] = false;
    }

    public static RaycastHit2D GetClosestHitInfo2D(Component self, Vector3 origin, Vector3 dir, float dist, int layerMask)
    {
        if (layerMask == 0)
            return default(RaycastHit2D);
        Vector2 o2 = new Vector2(origin.x, origin.y);
        Vector2 d2 = new Vector2(dir.x, dir.y);
        int count = Physics2D.RaycastNonAlloc(o2, d2, s_rayHits, dist, layerMask);
        if (count <= 0)
            return default(RaycastHit2D);

        GameObject selfGo = self.gameObject;
        int bestIdx = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            float frac = s_rayHits[i].fraction;
            if (frac == 0f) continue;
            float hitDist = s_rayHits[i].distance;
            if (hitDist >= bestDist) continue;
            Collider2D col = s_rayHits[i].collider;
            if (col != null && col.gameObject == selfGo) continue;
            bestDist = hitDist;
            bestIdx = i;
        }
        return bestIdx >= 0 ? s_rayHits[bestIdx] : default(RaycastHit2D);
    }

    public static SmartRaycastHit RaycastCameraBounds(SmartCollider2D self, Vector2 origin, Vector2 dir, float dist, int layerMask)
    {
        Bounds bounds = Level.RoomExtents;
        Vector3 bmin = bounds.min;
        Vector3 bmax = bounds.max;
        bool ceilWalk = Level.RoomExtentsCeilingWalkable;

        float bestT = float.MaxValue;
        float nx = 0f, ny = 0f;

        if (dir.x != 0f)
        {
            float invX = 1f / dir.x;
            float tMinX = (bmin.x - origin.x) * invX;
            if (tMinX > 0f && tMinX < dist && tMinX < bestT)
            {
                bestT = tMinX; nx = 1f; ny = 0f;
            }
            float tMaxX = (bmax.x - origin.x) * invX;
            if (tMaxX > 0f && tMaxX < dist && tMaxX < bestT)
            {
                bestT = tMaxX; nx = -1f; ny = 0f;
            }
        }
        if (dir.y != 0f)
        {
            float invY = 1f / dir.y;
            float tMinY = (bmin.y - origin.y) * invY;
            if (tMinY > 0f && tMinY < dist && tMinY < bestT)
            {
                bestT = tMinY; nx = 0f; ny = 1f;
            }
            if (ceilWalk)
            {
                float tMaxY = (bmax.y - origin.y) * invY;
                if (tMaxY > 0f && tMaxY < dist && tMaxY < bestT)
                {
                    bestT = tMaxY; nx = 0f; ny = -1f;
                }
            }
        }

        if (self.EnableCollision2D && layerMask != 0)
        {
            float rayDist = (bestT < dist) ? bestT : dist;
            int count = Physics2D.RaycastNonAlloc(origin, dir, s_rayHits, rayDist, layerMask);
            if (count > 0)
            {
                GameObject selfGo = self.gameObject;
                for (int i = 0; i < count; i++)
                {
                    if (s_rayHits[i].fraction == 0f) continue;
                    float hitDist = s_rayHits[i].distance;
                    if (hitDist >= bestT) continue;
                    Collider2D col = s_rayHits[i].collider;
                    if (col != null && col.gameObject == selfGo) continue;
                    bestT = hitDist;
                    Vector2 hn = s_rayHits[i].normal;
                    nx = hn.x; ny = hn.y;
                }
            }
        }

        if (bestT >= float.MaxValue)
            return null;

        Vector3 normal = new Vector3(nx, ny, 0f);
        Vector3 point = new Vector3(origin.x + dir.x * bestT, origin.y + dir.y * bestT, 0f);
        return new SmartRaycastHit(null, null, bestT, normal, point, null, null);
    }

    public static MummyPatrolBehaviour GetMovingPlatform(MummyPlatformCollider self)
    {
        if (s_patrolCount <= 0)
            return null;

        Transform tr = self.transform;
        float dist = self.SkinBottomWidth * tr.localScale.y + 0.0001f;
        Vector3 down3 = -tr.up;
        Vector2 down = new Vector2(down3.x, down3.y);
        int mask = (int)self.LayerCollision | (int)self.OneWayCollisionDown;
        IList<Vector3> pts = self.BottomCheckPoints;
        int npts = pts.Count;
        GameObject selfGo = null;

        for (int p = 0; p < npts; p++)
        {
            Vector3 wp = tr.TransformPoint(pts[p]);
            int count = Physics2D.RaycastNonAlloc(new Vector2(wp.x, wp.y), down, s_rayHits, dist, mask);
            if (count <= 0) continue;

            if (selfGo == null) selfGo = self.gameObject;
            int bestIdx = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (s_rayHits[i].fraction == 0f) continue;
                float hitDist = s_rayHits[i].distance;
                if (hitDist >= bestDist) continue;
                Collider2D col = s_rayHits[i].collider;
                if (col != null && col.gameObject == selfGo) continue;
                bestDist = hitDist;
                bestIdx = i;
            }
            if (bestIdx < 0) continue;

            Collider2D hitCol = s_rayHits[bestIdx].collider;
            if (hitCol == null) continue;
            int cid = hitCol.GetInstanceID();
            MummyPatrolBehaviour mb;
            if (!s_patrolCache.TryGetValue(cid, out mb))
            {
                mb = hitCol.GetComponentInParent<MummyPatrolBehaviour>();
                s_patrolCache[cid] = mb;
            }
            if (mb != null)
                return mb;
        }
        return null;
    }
}
