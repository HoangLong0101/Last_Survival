using Fusion;
using TMPro;
using UnityEngine;
using Projectiles;

public class AmmoDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _ammoText;
    [SerializeField] private TextMeshProUGUI _reloadText;
    [SerializeField] private GameObject _reloadIndicator;

    private WeaponMagazine _trackedMagazine;

    public void TrackWeapon(WeaponMagazine magazine)
    {
        _trackedMagazine = magazine;
    }

    private void Update()
    {
        if (_trackedMagazine == null)
        {
            if (_ammoText != null) _ammoText.text = "--";
            if (_reloadIndicator != null) _reloadIndicator.SetActive(false);
            if (_reloadText != null) _reloadText.gameObject.SetActive(false);
            return;
        }

        bool reloading = _trackedMagazine.IsReloading;

        if (_ammoText != null)
        {
            if (_trackedMagazine.HasUnlimitedAmmo && !_trackedMagazine.HasMagazine)
            {
                _ammoText.text = "Åá";
                _ammoText.color = Color.white;
            }
            else
            {
                string magText = _trackedMagazine.HasMagazine ? _trackedMagazine.MagazineAmmo.ToString() : "Åá";
                string resText = _trackedMagazine.HasUnlimitedAmmo ? "Åá" : _trackedMagazine.WeaponAmmo.ToString();
                
                _ammoText.text = $"{magText} / {resText}";
                _ammoText.color = (_trackedMagazine.HasMagazine && _trackedMagazine.MagazineAmmo == 0) ? Color.red : Color.white;
            }
        }

        if (_reloadIndicator != null)
            _reloadIndicator.SetActive(reloading);

        if (_reloadText != null)
            _reloadText.gameObject.SetActive(reloading);
    }
}
