using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Generators.RepeatableQuests;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Services.Commerce;
using System.Reflection;
using Path = System.IO.Path;
using HarmonyLib.Tools;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Helpers.Commerce;

namespace TarcoinDailies;



[Injectable(TypePriority = OnLoadOrder.Preload)]

public class TarcoinDailies(
    IEnumerable<IRuntimePatch> patches,
    ISptLogger<TarcoinDailies> logger,
    InventoryConfig inventoryConfig,
    JsonUtil jsonUtil,
    ModHelper modHelper

) : IOnLoad
{
    private static readonly string[] RewardGameModes = ["regular", "pve", "pvp-season"];
    public static string tarcoinItem = "69dd0de23dfe95d9e70b5ebb";

    private static readonly HashSet<MongoId> Currencies = [Money.ROUBLES, Money.DOLLARS, Money.EUROS];

    private static double multiplier = 1;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        string path;
        string configPath;
        try
        {
            path = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
            configPath = Path.Combine(path, "config.jsonc");
            multiplier = jsonUtil.DeserializeFromFile<ModConfig>(configPath).Multiplier;
        }
        catch (Exception ex)
        {
            logger.Error("Config could not be loaded, stopping mod loading", ex);
            return Task.CompletedTask;
        }


        foreach (var patch in patches)
        {
            patch.Enable();
        }

        inventoryConfig.CustomMoneyTpls.Add(tarcoinItem);

        logger.Success("[TarcoinDailies] Mod Loaded, With a multiplier of: " + multiplier);

        logger.Success("[TarcoinDailies] Tarcoin is now registered as a custom money type");

        return Task.CompletedTask;
    }


    // Taken from RepeatableQuestRewardGenerator in server-csharp source, don't know why this was protected
    internal static Reward GenerateItemReward(MongoId tpl, double count, int index, bool foundInRaid = true)
    {
        var id = new MongoId();
        var questRewardItem = new Reward
        {
            Id = new MongoId(),
            Unknown = false,
            GameMode = RewardGameModes,
            AvailableInGameEditions = [],
            Index = index,
            Target = id,
            Value = count,
            IsEncoded = false,
            FindInRaid = foundInRaid,
            Type = RewardType.Item,
            Items = [],
        };

        var rootItem = new Item
        {
            Id = id,
            Template = tpl,
            Upd = new Upd { StackObjectsCount = count, SpawnedInSession = foundInRaid },
        };
        questRewardItem.Items = [rootItem];

        return questRewardItem;
    }

    public static double GetAmountFromQuestMoney(List<Reward> rewards, HandbookHelper handbookHelper)
    {
        Item? result = null;
        foreach (Reward reward in rewards)
        {
            Item? money = reward.Items?.FirstOrDefault(item => Currencies.Contains(item.Template));
            if (money is not null)
            {
                result = money;
                break;
            }

        }

        if (result is null || result.Upd is null)
        {
            return 0;
        }

        double resultAmount = result.Upd.StackObjectsCount ?? 0;


        double amount = 0;
        if (result.Template == Money.ROUBLES)
        {
            amount = resultAmount;
        }
        else if (result.Template == Money.DOLLARS)
        {
            amount = handbookHelper.InRoubles(resultAmount, Money.DOLLARS);
        }
        else if (result.Template == Money.EUROS)
            amount = handbookHelper.InRoubles(resultAmount, Money.EUROS);


        return Math.Round(amount / 1000 * multiplier);
    }

}


[Injectable]
public class RepetablesRewardPatch : AbstractPatch
{
    private static ISptLogger<RepetablesRewardPatch> _logger = default!; // was used for debugging
    private static HandbookHelper _handbookHelper = default!;
    public RepetablesRewardPatch(ISptLogger<RepetablesRewardPatch> logger, HandbookHelper handbookHelper)
    {
        _logger = logger;
        _handbookHelper = handbookHelper;
    }
    protected override MethodBase? GetTargetMethod()
    {
        return typeof(RepeatableQuestRewardGenerator).GetMethod(nameof(RepeatableQuestRewardGenerator.GenerateReward)) ?? throw new InvalidOperationException("couldn't find patch");
    }

    [PatchPostfix]
    public static void Postfix(Dictionary<string, List<Reward>>? __result)
    {
        if (__result is null)
        {
            return;
        }
        List<Reward> rewards = __result["Success"];

        double amount = TarcoinDailies.GetAmountFromQuestMoney(rewards, _handbookHelper);

        var reward = TarcoinDailies.GenerateItemReward(TarcoinDailies.tarcoinItem, amount, (int)(rewards.Last().Index + 1), false);

        rewards.Add(reward);

    }
}


[Injectable]
public class RedeemRewardsPatch : AbstractPatch
{
    private static ISptLogger<RepetablesRewardPatch> _logger = default!; // was used for debugging

    private static TarcoinStoreService _tarcoinStoreService = default!;
    private static MailSendService _mailSendService = default!;

    private static ProfileHelper _profileHelper = default!;

    public RedeemRewardsPatch(TarcoinStoreService tarcoinStoreService, MailSendService mailSendService, ISptLogger<RepetablesRewardPatch> logger, ProfileHelper profileHelper)
    {
        _tarcoinStoreService = tarcoinStoreService;
        _mailSendService = mailSendService;
        _logger = logger;
        _profileHelper = profileHelper;
    }

    protected override MethodBase? GetTargetMethod()
    {
        return typeof(MailSendService).GetMethod(nameof(MailSendService.SendLocalisedNpcMessageToPlayer)) ?? throw new InvalidOperationException("couldn't find patch");
    }

    [PatchPrefix]
    public static void Prefix(IEnumerable<Item>? items, MongoId sessionId, MessageType messageType)
    {
        if (messageType != MessageType.QuestSuccess)
        {
            return;
        }
        if (items is null)
        {
            return;
        }
        var itemList = items as List<Item>;

        if (itemList is null)
        {
            return;
        }

        List<Item> itemsToRemove = new List<Item>();
        int amount = 0;

        foreach (Item item in itemList)
        {
            if (item.Template.ToString() == TarcoinDailies.tarcoinItem)
            {
                itemsToRemove.Add(item);
                amount += (int)item.Upd.StackObjectsCount;
            }

        }


        if (amount <= 0)
        {
            return;
        }

        foreach (Item item in itemsToRemove)
        {
            itemList.Remove(item);
        }

        _ = _tarcoinStoreService.CreditAsync(sessionId, amount);
        _mailSendService.SendSystemMessageToPlayer(sessionId, $"Added {amount} TarCoins to your balance.", null);
    }
}