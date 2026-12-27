using Windows.Networking.Connectivity;

namespace Folio.Services;

/// <summary>
/// Keeps the background auto-download off connections where it could cost
/// money: mobile data, roaming, and a plan over its data limit. Wi-Fi that
/// Windows marks as metered does not count, because an update is only about
/// 35 MB and Folio would otherwise never update itself there.
/// </summary>
public static class UpdateNetworkCostPolicy
{
    public static bool IsCostlyConnection()
    {
        try
        {
            ConnectionProfile? profile = NetworkInformation.GetInternetConnectionProfile();
            if (profile is null)
            {
                return false;
            }

            if (profile.IsWwanConnectionProfile)
            {
                return true;
            }

            ConnectionCost cost = profile.GetConnectionCost();
            return cost.Roaming || cost.OverDataLimit;
        }
        catch (Exception)
        {
            // Profile APIs can throw during connectivity transitions; a
            // transient failure must not disable auto-download outright.
            return false;
        }
    }
}
