using UnityEngine;

// What a character wears, drawn over the original granny, and the small sign that her power is ready.
// Separate scene objects, not children: Grandmother relies on child order. It copies whatever her own
// sprite does (pose, side, fading, night light), so nothing else has to know about it.
[DefaultExecutionOrder(100)] // after the throw poses and the night
internal sealed class CharacterLook : MonoBehaviour
{
    private Grandmother granny;
    private Transform root;
    private SpriteRenderer addOn, sign;

    private void LateUpdate()
    {
        if (granny == null) granny = GetComponent<Grandmother>();
        SpriteRenderer body = granny.Body;
        if (body == null) return; // she hasn't started yet
        if (root == null)
        {
            root = new GameObject("Character of " + name).transform;
            addOn = Make("Add-on");
            sign = Make("Power ready");
            sign.sortingOrder = 12; // with the power icons, above the night
        }

        Sprite art = body.enabled ? CharacterArt.Overlay(granny.Character, body.sprite) : null;
        addOn.enabled = art != null;
        if (art != null)
        {
            addOn.sprite = art;
            addOn.flipX = body.flipX;
            addOn.color = body.color;
            if (addOn.sharedMaterial != body.sharedMaterial) addOn.sharedMaterial = body.sharedMaterial;
            addOn.sortingLayerID = body.sortingLayerID;
            addOn.sortingOrder = body.sortingOrder;
            Transform b = body.transform;
            // The same order as her body, and a hair closer to the camera.
            addOn.transform.SetPositionAndRotation(b.position + Vector3.back * 0.01f, b.rotation);
            addOn.transform.localScale = b.lossyScale;
        }

        Sprite mark = granny.ShowsPowerSign ? CharacterArt.Sign(granny.Character) : null;
        sign.enabled = mark != null;
        if (mark == null) return;
        sign.sprite = mark;
        // In front of her and up, on the side of the road: behind her it would leave the screen at her start.
        float front = granny.Id == 1 ? 1 : -1;
        sign.transform.position = transform.position + new Vector3(front * 2.4f, 2.9f, 0);
    }

    private SpriteRenderer Make(string part)
    {
        var sr = new GameObject(part).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(root, false);
        sr.enabled = false;
        return sr;
    }

    private void OnEnable() { if (root != null) root.gameObject.SetActive(true); }
    private void OnDisable() { if (root != null) root.gameObject.SetActive(false); }
    private void OnDestroy() { if (root != null) Destroy(root.gameObject); }
}
