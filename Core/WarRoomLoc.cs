using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

public static class WarRoomLoc
{
	private const string ConfigPath = "user://warroom_loc.cfg";
	private const string CustomOverridePath = "user://warroom_loc_override.json";

	public static string CurrentLanguage { get; private set; } = "en";
	public static bool IsRussian => CurrentLanguage == "ru";
	public static Action OnLanguageChanged;

	private static bool _initialized = false;
	private static readonly Dictionary<string, string> CustomOverrides = new Dictionary<string, string>(StringComparer.Ordinal);

	public static void EnsureAttached(SceneTree tree)
	{
		EnsureInitialized();
		if (tree?.Root == null) return;
		if (tree.Root.GetNodeOrNull("WarRoomLocAgent") != null) return;

		WarRoomLocAgent agent = new WarRoomLocAgent { Name = "WarRoomLocAgent" };
		tree.Root.CallDeferred(Node.MethodName.AddChild, agent);
	}

	public static void EnsureInitialized()
	{
		if (_initialized) return;
		_initialized = true;

		ConfigFile cfg = new ConfigFile();
		if (cfg.Load(ConfigPath) == Error.Ok)
		{
			string saved = ((string)cfg.GetValue("loc", "language", "en")).Trim().ToLowerInvariant();
			CurrentLanguage = saved == "ru" ? "ru" : "en";
		}

		LoadCustomOverrides();
	}

	public static void LoadCustomOverrides()
	{
		CustomOverrides.Clear();
		try
		{
			string globalPath = ProjectSettings.GlobalizePath(CustomOverridePath);
			if (!File.Exists(globalPath)) return;
			var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(globalPath));
			if (dict == null) return;
			foreach (var kv in dict)
			{
				if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value))
					CustomOverrides[kv.Key] = kv.Value;
			}
		}
		catch (Exception ex)
		{
			GD.PrintErr($"WarRoomLoc override load error: {ex.Message}");
		}
	}

	public static void SetLanguage(string langCode)
	{
		EnsureInitialized();
		string normalized = string.Equals(langCode, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
		if (CurrentLanguage == normalized) return;

		CurrentLanguage = normalized;

		ConfigFile cfg = new ConfigFile();
		cfg.SetValue("loc", "language", CurrentLanguage);
		cfg.Save(ConfigPath);

		OnLanguageChanged?.Invoke();
	}

	public static void ToggleLanguage()
	{
		SetLanguage(IsRussian ? "en" : "ru");
	}

	public static string T(string enText)
	{
		EnsureInitialized();
		if (string.IsNullOrEmpty(enText) || !IsRussian) return enText;
		return TryTranslate(enText, out string ru) ? ru : enText;
	}

	public static bool TryTranslate(string source, out string translated)
	{
		translated = source;
		if (string.IsNullOrEmpty(source)) return false;

		if (CustomOverrides.TryGetValue(source, out string custom))
		{
			translated = custom;
			return true;
		}

		if (ExactRu.TryGetValue(source, out string exact))
		{
			translated = exact;
			return true;
		}

		string trimmed = source.Trim();
		if (trimmed.Length != source.Length && ExactRu.TryGetValue(trimmed, out string trimmedExact))
		{
			int lead = source.IndexOf(trimmed, StringComparison.Ordinal);
			string prefix = source.Substring(0, lead);
			string suffix = source.Substring(lead + trimmed.Length);
			translated = prefix + trimmedExact + suffix;
			return true;
		}

		foreach (var rule in PatternRules)
		{
			Match m = rule.Regex.Match(source);
			if (m.Success)
			{
				translated = rule.Formatter(m);
				return true;
			}
		}

		return false;
	}

	public static void TranslateTree(Node root, bool includeHidden)
	{
		if (root == null) return;
		EnsureInitialized();
		WalkNode(root, includeHidden, IsRussian);
	}

	private static void WalkNode(Node node, bool includeHidden, bool toRussian)
	{
		if (node == null || !GodotObject.IsInstanceValid(node)) return;
		if (node.HasMeta("_loc_skip")) return;

		if (!includeHidden)
		{
			if (node is CanvasItem ci && !ci.Visible) return;
			if (node is Window w && !w.Visible && w != node.GetTree()?.Root) return;
		}

		ApplyToNode(node, toRussian);

		int childCount = node.GetChildCount();
		for (int i = 0; i < childCount; i++)
		{
			WalkNode(node.GetChild(i), includeHidden, toRussian);
		}
	}

	private static void ApplyToNode(Node node, bool toRussian)
	{
		if (node is Control ctrl)
		{
			SyncProp(ctrl, "_loc_en_tip", "_loc_app_tip", ctrl.TooltipText, v => ctrl.TooltipText = v, toRussian);
		}

		if (node is Godot.Label lbl)
		{
			SyncProp(lbl, "_loc_en_txt", "_loc_app_txt", lbl.Text, v => lbl.Text = v, toRussian);
		}
		else if (node is Button btn && node is not OptionButton)
		{
			SyncProp(btn, "_loc_en_txt", "_loc_app_txt", btn.Text, v => btn.Text = v, toRussian);
		}
		else if (node is LineEdit le)
		{
			SyncProp(le, "_loc_en_ph", "_loc_app_ph", le.PlaceholderText, v => le.PlaceholderText = v, toRussian);
		}
		else if (node is TextEdit te)
		{
			SyncProp(te, "_loc_en_ph", "_loc_app_ph", te.PlaceholderText, v => te.PlaceholderText = v, toRussian);
		}
		else if (node is SpinBox sb)
		{
			SyncProp(sb, "_loc_en_pfx", "_loc_app_pfx", sb.Prefix, v => sb.Prefix = v, toRussian);
			SyncProp(sb, "_loc_en_sfx", "_loc_app_sfx", sb.Suffix, v => sb.Suffix = v, toRussian);
		}
		else if (node is TabContainer tc)
		{
			int count = tc.GetTabCount();
			for (int i = 0; i < count; i++)
			{
				int idx = i;
				SyncProp(tc, $"_loc_en_tab_{idx}", $"_loc_app_tab_{idx}", tc.GetTabTitle(idx), v => tc.SetTabTitle(idx, v), toRussian);
			}
		}

		if (node is AcceptDialog ad)
		{
			SyncProp(ad, "_loc_en_title", "_loc_app_title", ad.Title, v => ad.Title = v, toRussian);
			SyncProp(ad, "_loc_en_ok", "_loc_app_ok", ad.OkButtonText, v => ad.OkButtonText = v, toRussian);
			SyncProp(ad, "_loc_en_dlg", "_loc_app_dlg", ad.DialogText, v => ad.DialogText = v, toRussian);
			if (ad is ConfirmationDialog cd)
			{
				SyncProp(cd, "_loc_en_can", "_loc_app_can", cd.CancelButtonText, v => cd.CancelButtonText = v, toRussian);
			}
		}
	}

	private static void SyncProp(
		Node node,
		string enKey,
		string appKey,
		string currentVal,
		Action<string> setter,
		bool toRussian)
	{
		if (string.IsNullOrEmpty(currentVal)) return;

		bool hasApplied = node.HasMeta(appKey);
		string appliedVal = hasApplied ? (string)node.GetMeta(appKey) : null;

		if (!toRussian)
		{
			if (hasApplied && currentVal == appliedVal && node.HasMeta(enKey))
			{
				setter((string)node.GetMeta(enKey));
			}
			if (hasApplied) node.RemoveMeta(appKey);
			return;
		}

		// Already displaying our translated value
		if (hasApplied && currentVal == appliedVal) return;

		// Either never translated, or C# updated the text to a new English string
		if (TryTranslate(currentVal, out string ru))
		{
			node.SetMeta(enKey, currentVal);
			node.SetMeta(appKey, ru);
			setter(ru);
		}
	}

	// =========================================================================
	// EXACT EN -> RU UI DICTIONARY
	// =========================================================================

	private static readonly Dictionary<string, string> ExactRu = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		// --- Main Tabs & Global ---
		["XML Save Editor"] = "Редактор XML",
		["Campaign Dashboard"] = "Панель кампании",
		["Tech Tree"] = "Древо технологий",
		["SFX"] = "Звук",
		["Muted"] = "Без звука",
		["Close"] = "Закрыть",
		["Cancel"] = "Отмена",
		["Apply"] = "Применить",
		["Save"] = "Сохранить",
		["Load"] = "Загрузить",
		["Delete"] = "Удалить",
		["Remove"] = "Убрать",
		["Clear"] = "Очистить",
		["Defaults"] = "Сброс",
		["Required"] = "Обязательно",
		["Allowed"] = "Разрешено",
		["Enabled"] = "Включено",
		["Acknowledge"] = "Принято",

		// --- Login & Lobby ---
		["NEBULOUS WAR ROOM // COMMAND UPLINK"] = "NEBULOUS WAR ROOM // КАНАЛ КОМАНДОВАНИЯ",
		["Offline GM"] = "Офлайн ГМ",
		["Host Campaign (GM)"] = "Создать сервер (ГМ)",
		["Join (Commander)"] = "Войти (Командир)",
		["Launch locally in Game Master mode for solo prep, XML save editing, and campaign setup.\nYou can start hosting live at any time from the Comms menu."] =
			"Локальный режим Мастера Игры для подготовки кампании, редактирования XML и настройки правил.\nЗапустить сервер для игроков можно в любой момент через меню «Связь».",
		["Open an ENet server on this machine so Commanders can log in with their GM-assigned Callsign and Access Code."] =
			"Запустить ENet-сервер на этом ПК, чтобы Командиры могли подключиться по позывному и коду доступа от ГМ.",
		["UDP Port:"] = "Порт UDP:",
		["Host IP:"] = "IP сервера:",
		["IP / Tailscale / ZeroTier address"] = "IP / Tailscale / ZeroTier адрес",
		["Callsign:"] = "Позывной:",
		["Your assigned Commander name"] = "Ваш позывной Командира",
		["Access Code:"] = "Код доступа:",
		["PIN / Password from GM"] = "ПИН / пароль от ГМ",
		["Launch Command Deck"] = "Открыть командный мостик",
		["Launch Offline (Game Master)"] = "Запуск офлайн (Мастер Игры)",
		["Host Campaign Server (Game Master)"] = "Запустить сервер кампании (ГМ)",
		["Establish Uplink (Commander Login)"] = "Установить связь (Вход Командира)",
		["Authenticating with High Command..."] = "Авторизация в Верховном командовании...",
		["Greetings, Game Master"] = "Приветствую, Мастер Игры",
		["CLEARANCE: HIGH COMMAND // LOCAL SESSION"] = "ДОПУСК: ВЕРХОВНОЕ КОМАНДОВАНИЕ // ЛОКАЛЬНАЯ СЕССИЯ",
		["OFFLINE COMMAND MODE // FULL LEDGER AUTHORITY"] = "ОФЛАЙН-РЕЖИМ ГМ // ПОЛНЫЕ ПОЛНОМОЧИЯ",
		["Enter Command Deck >>"] = "Войти на командный мостик >>",
		["ESTABLISHING ENCRYPTED CARRIER..."] = "УСТАНОВКА ШИФРОВАННОГО КАНАЛА...",
		["SYNCHRONIZING SECTOR TELEMETRY..."] = "СИНХРОНИЗАЦИЯ ТЕЛЕМЕТРИИ СЕКТОРА...",
		["VERIFYING COMMAND CLEARANCE..."] = "ПРОВЕРКА УРОВНЯ ДОПУСКА...",
		["LOCKING CIC BRIDGE LINK..."] = "ПОДКЛЮЧЕНИЕ К БИЦ МОСТИКА...",
		["COMMAND DECK ONLINE"] = "КОМАНДНЫЙ МОСТИК В СЕТИ",
		["Return to Lobby"] = "В лобби",
		["Disconnect & Return"] = "Отключиться и выйти",
		["Disconnect / leave current session and return to the Login & Lobby screen"] = "Отключиться от текущей сессии и вернуться на экран входа",
		["Return to Login / Lobby screen (switch between Offline GM, Host, or Join)"] = "Вернуться в лобби (переключение Офлайн ГМ / Сервер / Вход)",
		["Stop hosting server and return to the Lobby?"] = "Остановить сервер и вернуться в лобби?",
		["Disconnect from High Command server and return to the Lobby?"] = "Отключиться от сервера и вернуться в лобби?",
		["Please enter both a Host IP and your Commander Callsign."] = "Введите IP сервера и позывной Командира.",

		// --- Campaign Dashboard Top Bar & Sidebar ---
		["Cycle:"] = "Цикл:",
		["<< Undo"] = "<< Отмена",
		["Advance Cycle >>"] = "След. цикл >>",
		["Ship Classes"] = "Классы кораблей",
		["Logistics"] = "Логистика",
		["Rules"] = "Правила",
		["Bureau"] = "Бюро",
		["⚔ Start Battle"] = "⚔ Начать бой",
		["Comms"] = "Связь",
		["Lobby"] = "Лобби",
		["Trades"] = "Сделки",
		["Save Campaign (.cpgn)"] = "Сохранить кампанию (.cpgn)",
		["Load Campaign (.cpgn)"] = "Загрузить кампанию (.cpgn)",
		["Configure Ship Classes & Cargo Limits"] = "Настроить классы кораблей, лимиты трюмов и роль судов снабжения",
		["Logistics Transfer & Trade Requests"] = "Передача ресурсов и торговые запросы",
		["Campaign Rules & Balance Config"] = "Правила кампании и баланс",
		["Official Dispatches, Rubber Stamps & Galactic News"] = "Официальные депеши, штампы и галактические новости",
		["Multiplayer Server & Commander Accounts"] = "Сервер мультиплеера и учётные записи Командиров",
		["Global Credits:"] = "Кредиты:",
		["Global RP:"] = "Очки иссл.:",
		["New Station Name"] = "Название новой станции",
		["+ Add Station"] = "+ Станция",
		["New Fleet Name"] = "Название нового флота",
		["+ Add Fleet"] = "+ Флот",
		["CAMPAIGN LOG"] = "ЖУРНАЛ КАМПАНИИ",
		["GAME MASTER [OFFLINE]"] = "МАСТЕР ИГРЫ [ОФЛАЙН]",
		["Initiate Combat Lockout"] = "Объявить боевую тревогу",
		["Engage Battle Stations"] = "Боевая тревога",
		["Enter Battle / Sector Name (locks all Commander terminals):"] = "Название боя / сектора (блокирует терминалы всех Командиров):",

		// --- Fleet & Station Cards / Editors ---
		["⚙ Engineering"] = "⚙ Инженерия",
		["⚙ Repairs!"] = "⚙ Ремонт!",
		["Assigned Command:"] = "Командование:",
		["+ Append .fleet"] = "+ Добавить .fleet",
		["⚙ Engineering & Repairs"] = "⚙ Инженерия и ремонт",
		["+ Add Ship"] = "+ Корабль",
		["Delete Fleet"] = "Удалить флот",
		["Save Changes"] = "Сохранить",
		["Submit Loadout Updates"] = "Отправить заметки",
		["Loadout / ammo notes..."] = "Боекомплект / заметки...",
		["Commander View: Edit ship Loadout / Ammo notes and submit to High Command."] = "Режим Командира: редактируйте заметки по БК и отправляйте в Штаб.",
		["Change vessel class (GM only)"] = "Изменить класс корабля (только ГМ)",
		["  ↳ Scav Mult:"] = "  ↳ Множ. трофеев:",
		["Tender / Aux"] = "Тендер / Снабж.",
		["Off-Map"] = "Вне карты",
		["Restores: "] = "Ремк.: ",
		["Replenishment vessel: acts as a mobile field-repair tender for its fleet"] = "Судно снабжения: мобильный полевой ремонт для своего флота",
		["Virtual logistics vessel tracked in War Room without spawning in tactical battles"] = "Виртуальное судно снабжения (учитывается в War Room без спавна в бою)",
		["Default Tender Restore capacity (0 = use Campaign Rules default)"] = "Запас ремкомплектов тендера (0 = по правилам кампании)",
		["[ANNIHILATED]"] = "[УНИЧТОЖЕН]",
		["[WRECK]"] = "[ОБЛОМКИ]",
		["[TOWED]"] = "[БУКСИР]",
		["[DMG]"] = "[ПОВР.]",
		["[TENDER]"] = "[ТЕНДЕР]",
		["[AUX-OFFMAP]"] = "[СНАБЖ.]",

		// --- Unknown Class Resolver ---
		["UNMAPPED SHIP CLASS DETECTED"] = "ОБНАРУЖЕН НЕИЗВЕСТНЫЙ КЛАСС КОРАБЛЯ",
		["One or more imported ships use a class not found in your Campaign Ruleset. Assign each to an existing class or add it as a new rule."] =
			"У импортированных кораблей обнаружен класс, отсутствующий в правилах кампании. Назначьте существующий класс или добавьте новый.",
		["Action:"] = "Действие:",
		["Rule Name:"] = "Название класса:",
		["Scav Mult:"] = "Множ. троф.:",
		["Keep Unmapped"] = "Оставить как есть",
		["Apply Class Rules"] = "Применить правила",

		// --- Campaign Rules Modal ---
		["CAMPAIGN RULES & BALANCE CONFIG"] = "ПРАВИЛА КАМПАНИИ И БАЛАНС",
		["CAMPAIGN RULES & BALANCE CONFIG (GM)"] = "ПРАВИЛА КАМПАНИИ И БАЛАНС (ГМ)",
		["ACTIVE CAMPAIGN RULES (READ-ONLY)"] = "АКТИВНЫЕ ПРАВИЛА КАМПАНИИ (ТОЛЬКО ЧТЕНИЕ)",
		["Export JSON"] = "Экспорт JSON",
		["Import JSON"] = "Импорт JSON",
		["Apply & Sync Rules"] = "Применить и синхр.",
		["All values save with your campaign and sync automatically to connected Commanders."] = "Все параметры сохраняются в кампании и синхронизируются с Командирами.",
		["Viewing active High Command campaign rules."] = "Просмотр активных правил кампании Верховного командования.",
		["Field Repairs & Restores"] = "Полевой ремонт и ремкомплекты",
		["Wharf & Resupply"] = "Верфь и снабжение",
		["Wrecks & Towing"] = "Обломки и буксировка",
		["Scavenge Generator"] = "Генератор трофеев",
		["Economy & Permissions"] = "Экономика и права",
		["Ship Restore HP Bonus above Functioning (% of MaxHP):"] = "Бонус ремкомплекта выше порога работы (% макс. ОЗ):",
		["Nebulous DC Upper Repair Bound (vanilla = 10%):"] = "Порог авто-ремонта DC в Nebulous (база = 10%):",
		["Replenishment Vessel / Tender Max Repair Cap (% MaxHP):"] = "Лимит ремонта судном снабжения / тендером (% макс. ОЗ):",
		["Default Tender Restore Capacity:"] = "Запас ремкомплектов тендера по умолчанию:",
		["Craft Restore Cost — Components:"] = "Цена создания ремкомплекта — Компоненты:",
		["Craft Restore Cost — Credits:"] = "Цена создания ремкомплекта — Кредиты:",
		["Craft Restore Build Time (Cycles, 0 = instant):"] = "Время создания ремкомплекта (циклы, 0 = сразу):",
		["Require 'Wharf' Module on Station for Full Overhaul:"] = "Требовать модуль «Wharf» на станции для капремонта:",
		["Wharf Overhaul Duration (Cycles, 0 = instant):"] = "Длительность ремонта на верфи (циклы, 0 = сразу):",
		["Repair Components per Destroyed Part:"] = "Компоненты за уничтоженный модуль:",
		["Repair Components per Damaged Part:"] = "Компоненты за повреждённый модуль:",
		["Repair Components per Consumed DC Restore:"] = "Компоненты за потраченный ремкомплект DC:",
		["Repair Credits per Destroyed Part:"] = "Кредиты за уничтоженный модуль:",
		["Repair Credits per Damaged Part:"] = "Кредиты за повреждённый модуль:",
		["Crew Replenishment Credits per Casualty:"] = "Кредиты за пополнение экипажа (за 1 потерю):",
		["Ammo Resupply Components per Munition Point:"] = "Компоненты на БК за 1 очко боеприпасов:",
		["Ammo Resupply Credits per Munition Point:"] = "Кредиты на БК за 1 очко боеприпасов:",
		["Repair Size Scaling Base (Ship Points = 1.0x):"] = "База масштаба цены ремонта (очки корабля = 1.0x):",
		["Repair Size Scaling Min Multiplier:"] = "Мин. множитель размера для ремонта:",
		["Repair Size Scaling Max Multiplier:"] = "Макс. множитель размера для ремонта:",
		["Credit Cost Rounding Increment:"] = "Шаг округления стоимости в кредитах:",
		["Carrier Craft Replacement Components per Point:"] = "Компоненты за замену палубной авиации (за очко):",
		["Carrier Craft Replacement Credits per Point:"] = "Кредиты за замену палубной авиации (за очко):",
		["Annihilated Threshold (0 Struct + Destroyed Socket %):"] = "Порог аннигиляции (0 прочности + % уничтож. модулей):",
		["Wreck Rebuild Cost Multiplier (% of Full Ship Cost):"] = "Стоимость восстановления обломков (% от цены корабля):",
		["Base Ship Build — Components per Ship Point:"] = "Базовая постройка — Компоненты за 1 очко корабля:",
		["Base Ship Build — Credits per Ship Point:"] = "Базовая постройка — Кредиты за 1 очко корабля:",
		["Wreck Rebuild Duration at Wharf (Cycles):"] = "Длительность восстановления на верфи (циклы):",
		["Towing Fuel Penalty per Towed Wreck (%):"] = "Штраф расхода топлива за 1 буксируемый остов (%):",
		["Towing Movement Delay (Extra Transit Cycles):"] = "Задержка перелёта при буксировке (доп. циклы):",
		["Victory Scavenge Multiplier (%):"] = "Множитель трофеев при Победе (%):",
		["Withdrawal Scavenge Multiplier (%):"] = "Множитель трофеев при Отступлении (%):",
		["Defeat Scavenge Multiplier (%):"] = "Множитель трофеев при Поражении (%):",
		["Minerals per 100 Enemy Points:"] = "Минералы за 100 очков врага:",
		["Components per 100 Enemy Points:"] = "Компоненты за 100 очков врага:",
		["Fuel per 100 Enemy Points:"] = "Топливо за 100 очков врага:",
		["Gas per 100 Enemy Points:"] = "Газ за 100 очков врага:",
		["Credits per 100 Enemy Points:"] = "Кредиты за 100 очков врага:",
		["Random Roll Lower Bound (%):"] = "Нижняя граница случайного разброса (%):",
		["Random Roll Upper Bound (%):"] = "Верхняя граница случайного разброса (%):",
		["Compatible Enemy Ammo Recovery Chance (%):"] = "Шанс захвата совместимого БК врага (%):",
		["Foreign Enemy Ammo Recovery Chance (%):"] = "Шанс захвата несовместимого БК врага (%):",
		["Annihilated Hull Scavenge Multiplier (%):"] = "Множитель трофеев с аннигилированного корпуса (%):",
		["Evacuated / Intact Hulk Scavenge Multiplier (%):"] = "Множитель трофеев с покинутого корпуса (%):",
		["Damaged Wreck Base Integrity Multiplier (%):"] = "Базовый множитель сохранности остова (%):",
		["Damaged Wreck Remaining Structure Bonus (%):"] = "Бонус трофеев за остаток прочности остова (%):",
		["Recovered Enemy Ammo Yield Min (%):"] = "Мин. доля извлекаемого БК врага (%):",
		["Recovered Enemy Ammo Yield Max (%):"] = "Макс. доля извлекаемого БК врага (%):",
		["Enforce Station Warehouse Overflow Trimming:"] = "Срезать излишки при переполнении склада станции:",
		["Trim excess cargo on cycle advance"] = "Удалять излишки при смене цикла",
		["Default Starter Station Warehouse Capacity:"] = "Стартовая вместимость склада новой станции:",
		["Allow Commanders to Trigger Field Repairs:"] = "Разрешить Командирам полевой ремонт:",
		["Allow Commanders to Queue Restore Crafting:"] = "Разрешить Командирам производство ремкомплектов:",
		["Allow Commanders to Book Wharf Overhauls:"] = "Разрешить Командирам заказ ремонта на верфи:",
		["Allow Commanders to Send Official Dispatches:"] = "Разрешить Командирам отправлять депеши:",
		["Allow Commanders to Apply Non-GM Rubber Stamps:"] = "Разрешить Командирам ставить не-ГМ штампы:",
		["Show Live Incoming Dispatch & Breaking News Popups:"] = "Показывать всплывающие уведомления Бюро и Новостей:",

		// --- Fleet Engineering Modal ---
		["FLEET ENGINEERING & DRYDOCK"] = "ИНЖЕНЕРИЯ ФЛОТА И ДОК",
		["FLEET VESSELS:"] = "КОРАБЛИ ФЛОТА:",
		["(No ships in fleet)"] = "(Во флоте нет кораблей)",
		["Select a vessel to perform field repairs, craft Restores, book Wharf overhauls, or handle wrecks."] =
			"Выберите корабль для полевого ремонта, создания ремкомплектов, капремонта на верфи или работы с обломками.",
		["Read-only inspection (fleet is assigned to another command)."] = "Режим просмотра (флот закреплён за другим командованием).",
		["All tracked components and internal compartments are intact."] = "Все отслеживаемые модули и внутренние отсеки целы.",
		["GM 100%"] = "ГМ 100%",
		["Pay Comp From:"] = "Списать Комп. из:",
		["Qty: "] = "Шт: ",
		["+ Craft Ship Restore"] = "+ Создать ремк. корабля",
		["+ Craft Tender Restore"] = "+ Создать ремк. тендера",
		["Include Ammo Resupply"] = "Пополнить боекомплект",
		["Order Wharf Overhaul"] = "Заказать ремонт на верфи",
		["Overhaul In Progress"] = "Идёт ремонт на верфи",
		["WRECK STATUS: ANNIHILATED (CORE / STRUCTURE LOSS — UNRECOVERABLE)"] = "СТАТУС ОБЛОМКОВ: АННИГИЛИРОВАН (ВОССТАНОВЛЕНИЕ НЕВОЗМОЖНО)",
		["WRECK RECOVERY & SALVAGE OPERATIONS"] = "ЭВАКУАЦИЯ И РАЗБОР ОБЛОМКОВ",
		["Hull structure collapsed and internal modules were obliterated. Cannot be salvaged or towed for rebuild."] =
			"Силовой набор разрушен, внутренние отсеки уничтожены. Буксировка и разбор невозможны.",
		["Release Tow (Leave Adrift)"] = "Сбросить буксир (бросить остов)",
		["Rebuild In Progress"] = "Идёт восстановление",
		["Write Off & Remove Hull From Roster"] = "Списать и удалить корпус из реестра",
		["GM MANUAL OVERRIDE & TENDER CONTROLS (NPC PLANETS / SPECIAL EVENTS)"] = "РУЧНОЕ УПРАВЛЕНИЕ ГМ И НАСТРОЙКИ ТЕНДЕРА (NPC / СОБЫТИЯ)",
		["Class:"] = "Класс:",
		["Commander..."] = "Командир...",
		["Replenishment Vessel"] = "Судно снабжения",
		["Virtual (Off-Map)"] = "Виртуальное (вне карты)",
		["Ship R: "] = "РК: ",
		["Tender R: "] = "Тенд.: ",
		["Cap: "] = "До: ",
		["Apply Config"] = "Применить",
		["Reassign Fleet:"] = "Перевести во флот:",
		["New fleet name..."] = "Название нового флота...",
		["⇄ Move Ship"] = "⇄ Перевести корабль",
		["GM Free Instant Full Overhaul + Ammo (NPC Planet / Event)"] = "ГМ: Мгновенный полный ремонт + БК (бесплатно)",
		["GM Free Hull Only"] = "ГМ: Только корпус",

		// --- Battle Resolver Overlay ---
		["ALL COMMANDER TERMINALS LOCKED — RESOLVE BATTLE WHEN MATCH CONCLUDES"] = "ТЕРМИНАЛЫ КОМАНДИРОВ ЗАБЛОКИРОВАНЫ — ЗАВЕРШИТЕ БОЙ ПО ОКОНЧАНИИ МАТЧА",
		["COMBAT ENGAGEMENT IN PROGRESS — ALL COMMAND TERMINALS LOCKED BY HIGH COMMAND"] = "ИДЁТ БОЕВОЕ СТОЛКНОВЕНИЕ — ВСЕ ТЕРМИНАЛЫ ЗАБЛОКИРОВАНЫ ШТАБОМ",
		["End: Victory >>"] = "Итог: Победа >>",
		["End: Withdrawal >>"] = "Итог: Отступление >>",
		["End: Defeat >>"] = "Итог: Поражение >>",
		["BATTLE RESOLVER & SCAVENGE GENERATOR"] = "РАЗБОР БОЯ И ГЕНЕРАТОР ТРОФЕЕВ",
		["Outcome:"] = "Исход:",
		["Back to Lockout"] = "Назад к тревоге",
		["Battle Name / Sector..."] = "Название боя / сектора...",
		["Load Latest .sksave"] = "Последний .sksave",
		["Browse .sksave..."] = "Выбрать .sksave...",
		["Quick Randomize Manual Loot"] = "Случайные трофеи вручную",
		["No .sksave loaded (Manual Reward Mode)"] = ".sksave не загружен (ручной режим)",
		["No .sksave loaded (Manual Mode — Catalog Ready)"] = ".sksave не загружен (ручной режим — каталог готов)",
		["No .sksave loaded (Manual Mode)"] = ".sksave не загружен (ручной режим)",
		["Sync Campaign Ships' Damage, Restores & Wrecks (GUID-first)"] = "Синхронизировать урон, ремкомплекты и потери кораблей (по GUID)",
		["BATTLE PARTICIPANTS — ASSIGN ROLES (CAMPAIGN / NPC ALLY / ENEMY):"] = "УЧАСТНИКИ БОЯ — РОЛИ (КАМПАНИЯ / СОЮЗНИК NPC / ВРАГ):",
		["ENEMY SHIPS — TOGGLE SALVAGEABLE WRECKS:"] = "КОРАБЛИ ПРОТИВНИКА — ОТМЕТЬТЕ ДОСТУПНЫЕ ДЛЯ СБОРА:",
		["ALLIED FLEET TELEMETRY (DAMAGE, RESTORES & LOSSES):"] = "ТЕЛЕМЕТРИЯ ФЛОТА КАМПАНИИ (УРОН, РЕМКОМПЛЕКТЫ, ПОТЕРИ):",
		["Load a .sksave to assign participant roles."] = "Загрузите .sksave для распределения ролей участников.",
		["Load a .sksave to inspect enemy wrecks."] = "Загрузите .sksave для осмотра вражеских обломков.",
		["Load a .sksave to inspect campaign ship damage."] = "Загрузите .sksave для анализа повреждений кораблей.",
		["AWARDED SALVAGE & SPOILS (EDITABLE):"] = "ТРОФЕИ И ДОБЫЧА (РЕДАКТИРУЕМО):",
		["Re-Roll Scavenge"] = "Перебросить трофеи",
		["Deliver To:"] = "Доставить в:",
		["Credits: "] = "Кредиты: ",
		["Minerals: "] = "Минералы: ",
		["Gas: "] = "Газ: ",
		["Components: "] = "Компоненты: ",
		["Fuel: "] = "Топливо: ",
		["Recovered Munitions / Consumables (Editable):"] = "Захваченные боеприпасы и расходники (редактируемо):",
		["SCAVENGE ROLL BREAKDOWN:"] = "ДЕТАЛИЗАЦИЯ БРОСКА ТРОФЕЕВ:",
		["Confirm & Broadcast Battle Outcome >>"] = "Подтвердить и разослать итоги боя >>",
		["VICTORY"] = "ПОБЕДА",
		["DEFEAT"] = "ПОРАЖЕНИЕ",
		["TACTICAL WITHDRAWAL"] = "ТАКТИЧЕСКОЕ ОТСТУПЛЕНИЕ",
		["Return to Command Deck"] = "Вернуться на командный мостик",

		// --- Bureaucracy & Galactic News ---
		["COMMAND BUREAUCRACY // DISPATCHES & GALACTIC NEWS"] = "БЮРО КОМАНДОВАНИЯ // ДЕПЕШИ И ГАЛАКТИЧЕСКИЕ НОВОСТИ",
		["COMMAND BUREAUCRACY // DISPATCHES & GALACTIC NEWS  [GM]"] = "БЮРО КОМАНДОВАНИЯ // ДЕПЕШИ И ГАЛАКТИЧЕСКИЕ НОВОСТИ  [ГМ]",
		["Official Dispatches"] = "Официальные депеши",
		["Galactic News"] = "Галактические новости",
		["Seals, Stamps & Outlets"] = "Печати, штампы и СМИ",
		["ASCII Seals"] = "ASCII-печати",
		["Rubber Stamps"] = "Штампы",
		["News Outlets"] = "Новостные каналы",
		["Filter dispatches..."] = "Поиск депеш...",
		["+ Compose"] = "+ Написать",
		["(No official dispatches yet)"] = "(Официальных депеш пока нет)",
		["Stamp:"] = "Штамп:",
		["Slam Stamp"] = "Поставить штамп",
		["Reply (RE:)"] = "Ответить (RE:)",
		["Copy for Discord"] = "Копировать для Discord",
		["COMPOSE OFFICIAL DISPATCH"] = "СОЗДАНИЕ ОФИЦИАЛЬНОЙ ДЕПЕШИ",
		["Template:"] = "Шаблон:",
		["Load Template"] = "Загрузить шаблон",
		["Seal:"] = "Печать:",
		["Subject / Document Title:"] = "Тема / заголовок документа:",
		["Sender (Rank & Name):"] = "Отправитель (звание и имя):",
		["Organization / Unit:"] = "Организация / соединение:",
		["Recipient (To):"] = "Получатель (кому):",
		["Classification:"] = "Гриф секретности:",
		["Distribution / Access:"] = "Доступ / рассылка:",
		["Document Body:"] = "Текст документа:",
		["Enter official dispatch text..."] = "Введите текст официальной депеши...",
		["Transmit Official Dispatch >>"] = "Отправить официальную депешу >>",
		["BROADCAST ARCHIVE:"] = "АРХИВ ВЫПУСКОВ:",
		["+ Broadcast"] = "+ Выпуск",
		["(No Galactic News broadcasts yet)"] = "(Выпусков новостей пока нет)",
		["Copy Broadcast for Discord"] = "Копировать выпуск для Discord",
		["Delete Issue"] = "Удалить выпуск",
		["COMPOSE GALACTIC NEWS BROADCAST"] = "СОЗДАНИЕ ВЫПУСКА ГАЛАКТИЧЕСКИХ НОВОСТЕЙ",
		["Broadcast Banner Header:"] = "Заголовок шапки выпуска:",
		["Channel Access Label:"] = "Пометка доступа каналов:",
		["Visible Audience:"] = "Аудитория:",
		["Priority Alert:"] = "Срочность:",
		["BREAKING NEWS (triggers live emergency banner + sting for all recipients)"] = "СРОЧНЫЙ ВЫПУСК (включает экстренный баннер и сигнал у всех получателей)",
		["OUTLET ARTICLES (STACK MULTIPLE SOURCES IN ONE ISSUE):"] = "МАТЕРИАЛЫ СМИ (МОЖНО ДОБАВИТЬ НЕСКОЛЬКО ИСТОЧНИКОВ В ОДИН ВЫПУСК):",
		["+ Add Outlet Article"] = "+ Добавить источник",
		["Outlet:"] = "Источник:",
		["Article Headline..."] = "Заголовок новости...",
		["Article body / faction reaction..."] = "Текст новости / реакция фракции...",
		["Publish Galactic Broadcast >>"] = "Опубликовать новостной выпуск >>",
		["Customize ASCII faction seals, rubber stamps & news outlets for your campaign setting."] =
			"Настройте ASCII-печати фракций, штампы и новостные каналы под сеттинг вашей кампании.",
		["Export Pack (.json)"] = "Экспорт пакета (.json)",
		["Import Pack (.json)"] = "Импорт пакета (.json)",
		["Save & Sync Registry"] = "Сохранить и синхр. реестр",
		["+ New Seal"] = "+ Печать",
		["+ New Stamp"] = "+ Штамп",
		["+ New Outlet"] = "+ Канал СМИ",
		["Seal Name..."] = "Название печати...",
		["Restrict to Faction (blank = any)..."] = "Только для фракции (пусто = все)...",
		["GM Only"] = "Только ГМ",
		["Paste ASCII / Unicode block seal here..."] = "Вставьте ASCII / Unicode печать сюда...",
		["Stamp Text:"] = "Текст штампа:",
		["Sub-Text (optional):"] = "Подпись штампа (необяз.):",
		["Ink Color (Hex, e.g. #ff5555):"] = "Цвет чернил (Hex, напр. #ff5555):",
		["Restrict to Faction (blank = any):"] = "Только для фракции (пусто = все):",
		["Only Game Master can slam this stamp"] = "Только Мастер Игры может ставить этот штамп",
		["Outlet Name:"] = "Название СМИ:",
		["Tagline / Desk:"] = "Рубрика / подпись:",
		["Accent Color (Hex):"] = "Цвет акцента (Hex):",
		["TRANSMITTING OFFICIAL DISPATCH..."] = "ПЕРЕДАЧА ОФИЦИАЛЬНОЙ ДЕПЕШИ...",
		["BROADCASTING ON SUBSPACE..."] = "ПЕРЕДАЧА В ПОЧТОВУЮ СЕТЬ СЕКТОРА...",
		["ENCRYPTING SEAL & HEADER..."] = "ШИФРОВАНИЕ ПЕЧАТИ И ЗАГОЛОВКА...",
		["ROUTING VIA SUBSPACE RELAY..."] = "МАРШРУТИЗАЦИЯ ЧЕРЕЗ РЕЛЕ ПОДПРОСТРАНСТВА...",
		["✓ MESSAGE SENT"] = "✓ СООБЩЕНИЕ ОТПРАВЛЕНО",
		["✓ BROADCAST TRANSMITTED"] = "✓ ВЫПУСК ОПУБЛИКОВАН",
		["  /// BREAKING ///  "] = "  /// СРОЧНО ///  ",
		["Open Broadcast"] = "Открыть выпуск",
		["Read Document >>"] = "Читать документ >>",
		["Read Bulletin >>"] = "Читать выпуск >>",
		["Inspect Paperwork >>"] = "Открыть документ >>",

		// --- Comms & Accounts Modal ---
		["COMMS UPLINK & COMMANDER ACCOUNTS"] = "КАНАЛ СВЯЗИ И УЧЁТНЫЕ ЗАПИСИ КОМАНДИРОВ",
		["Server: OFFLINE"] = "Сервер: ОФЛАЙН",
		["Server: OFFLINE (Local GM Mode)"] = "Сервер: ОФЛАЙН (Локальный ГМ)",
		["Port:"] = "Порт:",
		["Start Hosting"] = "Запустить сервер",
		["Stop Hosting"] = "Остановить сервер",
		["Allow Commanders to spend Global RP on Tech Tree nodes"] = "Разрешить Командирам тратить общие ОИ в Древе технологий",
		["Commander Briefing (shown on Greetings screen):"] = "Брифинг для Командиров (на экране приветствия):",
		["Registered Commander Accounts:"] = "Зарегистрированные Командиры:",
		["RANK"] = "ЗВАНИЕ",
		["CALLSIGN"] = "ПОЗЫВНОЙ",
		["ACCESS CODE"] = "КОД ДОСТУПА",
		["FACTION"] = "ФРАКЦИЯ",
		["Rank"] = "Звание",
		["Callsign"] = "Позывной",
		["Access Code"] = "Код доступа",
		["Faction"] = "Фракция",
		["+ Add"] = "+ Доб.",
		["Connected Commanders:"] = "Подключённые Командиры:",
		["No Commanders connected."] = "Нет подключённых Командиров.",
		["Kick"] = "Кикнуть",

		// --- XML Save Editor ---
		["Load Save"] = "Открыть сейв",
		["Export Save"] = "Экспорт сейва",
		["Import .fleet"] = "Импорт .fleet",
		["Nebulous Folder"] = "Папка Nebulous",
		["Search XML tag or value..."] = "Поиск XML-тега или значения...",
		["Find Next"] = "Найти далее",
		["Reload Catalog"] = "Обновить каталог",
		["Sanitizer & Carriers"] = "Санитайзер и авианосцы",
		["Debrief & Drydock Patcher"] = "Разбор и патчер дока",
		["Manual XML Inspector"] = "Ручной инспектор XML",
		["Active XML: None loaded"] = "Активный XML: не загружен",
		["1. INJECTOR MOD // .sksave → PersistentFleet.save"] = "1. ИНЖЕКТОР // .sksave → PersistentFleet.save",
		["Extract & strip CraftHangarState blocks (required for MP carrier spawns)"] = "Извлечь и вырезать CraftHangarState (нужно для спавна авианосцев в MP)",
		["Strip TrackPoolState (sensor track history — huge bloat reduction)"] = "Удалить TrackPoolState (история сенсоров — сильно уменьшает размер)",
		["Strip BulkObjects (debris & stray projectiles)"] = "Удалить BulkObjects (обломки и шальные снаряды)",
		["Strip Camera block"] = "Удалить блок Camera",
		["Strip ScenarioState block"] = "Удалить блок ScenarioState",
		["Strip Map block (lets lobby pick a new map)"] = "Удалить блок Map (позволяет выбрать новую карту в лобби)",
		["Reset ElapsedTime to 0"] = "Сбросить ElapsedTime в 0",
		["Sanitize Loaded Save"] = "Очистить загруженный сейв",
		["Export PersistentFleet.save"] = "Экспорт PersistentFleet.save",
		["Compile Ledger Repairs → Loaded Save"] = "Вшить ремонты с Панели → Загруженный сейв",
		["Copy Compact XML Schema to Clipboard"] = "Скопировать компактную схему XML",
		["2. CARRIER AIR-WING SYNC (.fleet Workaround)"] = "2. СИНХРОНИЗАЦИЯ АВИАКРЫЛА (.fleet)",
		["Adjust surviving / replacement strike craft directly in a carrier's .fleet file so MP spawns match battle losses."] =
			"Корректируйте число выжившей и новой авиации прямо в .fleet файле авианосца для точного спавна в MP.",
		["Open Carrier .fleet"] = "Открыть .fleet авианосца",
		["AUTOMATION DEBRIEF & TELEMETRY LOG:"] = "ЖУРНАЛ АВТОМАТИЗАЦИИ И ТЕЛЕМЕТРИИ:",
		["+ Import Fleet → Dashboard"] = "+ Импорт флота → Панель",

		// --- PersistentFleet.save Distribution (2.5a) ---
		["Share PersistentFleet"] = "Раздать PersistentFleet",
		["Share Save..."] = "Раздать сейв...",
		["Distribute PersistentFleet.save to Commanders"] = "Разослать PersistentFleet.save всем Командирам",
		["Path to PersistentFleet.save..."] = "Путь к PersistentFleet.save...",
		["Browse..."] = "Обзор...",
		["DISTRIBUTE PERSISTENTFLEET.SAVE"] = "РАЗДАЧА PERSISTENTFLEET.SAVE",
		["Source Save File (installed on Commanders' PCs as PersistentFleet.save):"] = "Исходный файл (установится у Командиров как PersistentFleet.save):",
		["Select PersistentFleet.save..."] = "Выберите PersistentFleet.save...",
		["Dispatch Note:"] = "Заметка к отправке:",
		["Send to All Connected Commanders >>"] = "Отправить всем Командирам >>",
		["PERSISTENTFLEET.SAVE DELIVERY"] = "ДОСТАВКА PERSISTENTFLEET.SAVE",
		["Resend All"] = "Повторить всем",
		["Resend"] = "Повтор",
		["INCOMING PERSISTENTFLEET.SAVE"] = "ВХОДЯЩИЙ ФАЙЛ PERSISTENTFLEET.SAVE",
		["Set Nebulous Folder..."] = "Папка Nebulous...",
		["Accept & Install Save"] = "Принять и установить",
		["Decline"] = "Отклонить",
		["Installed ✓"] = "Установлено ✓",
		["✓ Installed"] = "✓ Установлено",
		["✗ Declined"] = "✗ Отклонено",
		["✗ Failed"] = "✗ Ошибка",
		["Waiting..."] = "Ожидание...",
		["Offline"] = "Офлайн",
		["Any existing PersistentFleet.save will be backed up to PersistentFleet.save.bak."] = "Текущий PersistentFleet.save будет сохранён в резервную копию (.bak).",

		// --- Tech Tree ---
		["Mode: Research (Switch to Edit)"] = "Режим: Исследование (в редактор)",
		["Mode: Edit (Switch to Research)"] = "Режим: Редактор (в исследование)",
		["Research Mode: Click a blue card to spend RP and unlock it."] = "Режим исследования: нажмите на доступную карточку, чтобы открыть её за ОИ.",
		["Edit Mode: Drag cards, click to edit/delete, right-click to add nodes."] = "Режим редактора: перетаскивайте узлы, ЛКМ — правка, ПКМ — добавить.",
		["UNLOCKED"] = "ОТКРЫТО",
		["Income: None"] = "Доход: нет",

		// --- Units & Suffixes ---
		[" Cr"] = " кр.",
		[" pts"] = " очк."
	};

	// =========================================================================
	// PATTERN RULES FOR DYNAMIC LABELS (NUMBERS / NAMES PRESERVED)
	// =========================================================================

	private class PatternRule
	{
		public Regex Regex;
		public Func<Match, string> Formatter;
	}

	private static readonly List<PatternRule> PatternRules = new List<PatternRule>
	{
		new PatternRule
		{
			Regex = new Regex(@"^Bureau \((\d+)\)$"),
			Formatter = m => $"Бюро ({m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Trades \((\d+)\)$"),
			Formatter = m => $"Сделки ({m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Comms \((\d+) Online\)$"),
			Formatter = m => $"Связь ({m.Groups[1].Value} в сети)"
		},
		new PatternRule
		{
			Regex = new Regex(@"^GAME MASTER \[HOST :(\d+)\]$"),
			Formatter = m => $"МАСТЕР ИГРЫ [СЕРВЕР :{m.Groups[1].Value}]"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Greetings, (.+)$"),
			Formatter = m => $"Приветствую, {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^UPLINK ACTIVE // HOSTING ON UDP PORT (\d+)$"),
			Formatter = m => $"КАНАЛ АКТИВЕН // СЕРВЕР НА UDP-ПОРТУ {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^FACTION: (.+)  //  CLEARANCE: FLEET COMMANDER$"),
			Formatter = m => $"ФРАКЦИЯ: {m.Groups[1].Value}  //  ДОПУСК: КОМАНДИР ФЛОТА"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Server: ONLINE \(UDP :(\d+) — (\d+) Connected\)$"),
			Formatter = m => $"Сервер: В СЕТИ (UDP :{m.Groups[1].Value} — подключено: {m.Groups[2].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Stop hosting \((\d+) Commander\(s\) connected\) and return to the Lobby\?$"),
			Formatter = m => $"Остановить сервер (подключено Командиров: {m.Groups[1].Value}) и вернуться в лобби?"
		},
		new PatternRule
		{
			Regex = new Regex(@"^ENGAGEMENT TIME  T\+ (\d+:\d+)$"),
			Formatter = m => $"ВРЕМЯ БОЯ  T+ {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^(.+)  //  BATTLE CONCLUDED$"),
			Formatter = m => $"{m.Groups[1].Value}  //  БОЙ ЗАВЕРШЁН"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Loaded: (.+) \((\d+) ships\)$"),
			Formatter = m => $"Загружено: {m.Groups[1].Value} ({m.Groups[2].Value} кор.)"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Catalog Loaded: (\d+) hulls, (\d+) components, (\d+) munitions, (\d+) spaceframes$"),
			Formatter = m => $"Каталог загружен: {m.Groups[1].Value} корп., {m.Groups[2].Value} модулей, {m.Groups[3].Value} БП, {m.Groups[4].Value} ЛА"
		},
		new PatternRule
		{
			Regex = new Regex(@"^FLEET ENGINEERING // (.+)$"),
			Formatter = m => $"ИНЖЕНЕРИЯ ФЛОТА // {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Ship Restore \(→(.+)\)$"),
			Formatter = m => $"Ремк. кор. (→{m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Tender \(→(.+)\)$"),
			Formatter = m => $"Тендер (→{m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Bill: (\d+) Comp, (\d+) Cr$"),
			Formatter = m => $"Счёт: {m.Groups[1].Value} Комп., {m.Groups[2].Value} Кр."
		},
		new PatternRule
		{
			Regex = new Regex(@"^⚓ Attach Tow \((\+\d+% Fuel, \+\d+c)\)$"),
			Formatter = m => $"⚓ Взять на буксир ({m.Groups[1].Value.Replace("Fuel", "топл.").Replace("c", "ц.")})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Scrap & Salvage Hull \((.+)\)$"),
			Formatter = m => $"Разобрать остов ({m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Rebuild at Wharf \((.+)\)$"),
			Formatter = m => $"Восстановить на верфи ({m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^⇄ Detach '(.+)'$"),
			Formatter = m => $"⇄ Отделить «{m.Groups[1].Value}»"
		},
		new PatternRule
		{
			Regex = new Regex(@"^⚓ TOWING: (.+)$"),
			Formatter = m => $"⚓ НА БУКСИРЕ: {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^INCOMING DISPATCH // (.+)$"),
			Formatter = m => $"ВХОДЯЩАЯ ДЕПЕША // {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^NEW BROADCAST // (.+)$"),
			Formatter = m => $"НОВЫЙ ВЫПУСК // {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^DOCUMENT STAMPED \[(.+)\]$"),
			Formatter = m => $"ПОСТАВЛЕН ШТАМП [{m.Groups[1].Value}]"
		},
		new PatternRule
		{
			Regex = new Regex(@"^DISPATCH LOGGED // (.+)$"),
			Formatter = m => $"ЗАРЕГИСТРИРОВАНО // {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^1\. FIELD REPAIRS  \(Ship Restore: Threshold \+(\d+)% MaxHP  \|  Tender: (\d+)% MaxHP\)$"),
			Formatter = m => $"1. ПОЛЕВОЙ РЕМОНТ  (Ремк. корабля: порог +{m.Groups[1].Value}% ОЗ  |  Тендер: {m.Groups[2].Value}% ОЗ)"
		},
		new PatternRule
		{
			Regex = new Regex(@"^2\. FABRICATE RESTORES  \(Cost: (\d+) Comp, (\d+) Cr  \|  Time: (.+)\)$"),
			Formatter = m => $"2. ПРОИЗВОДСТВО РЕМКОМПЛЕКТОВ  (Цена: {m.Groups[1].Value} Комп., {m.Groups[2].Value} Кр.  |  Время: {m.Groups[3].Value.Replace("cycle(s)", "цикл.").Replace("Instant", "сразу")})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^3\. WHARF FULL OVERHAUL & RESUPPLY  \(Restores 100% Hull, Armor, Crew & Restores  \|  Time: (.+)\)$"),
			Formatter = m => $"3. КАПРЕМОНТ НА ВЕРФИ И БК  (100% корпус, броня, экипаж и ремк.  |  Время: {m.Groups[1].Value.Replace("cycle(s)", "цикл.").Replace("Instant", "сразу")})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Unknown Class: \[(.+)\]   —   Affects (\d+) ship\(s\): (.+)$"),
			Formatter = m => $"Неизвестный класс: [{m.Groups[1].Value}]   —   Кораблей ({m.Groups[2].Value}): {m.Groups[3].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^▶ Fleet Details \((.+)\)$"),
			Formatter = m => $"▶ Детали флота ({m.Groups[1].Value})"
		},
		new PatternRule
		{
			Regex = new Regex(@"^▼ Hide Details$"),
			Formatter = _ => "▼ Скрыть детали"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Available RP: (\d+)$"),
			Formatter = m => $"Доступно ОИ: {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^LOCKED \((\d+) RP\)$"),
			Formatter = m => $"ЗАКРЫТО ({m.Groups[1].Value} ОИ)"
		},
		new PatternRule
		{
			Regex = new Regex(@"^(\d+) RP$"),
			Formatter = m => $"{m.Groups[1].Value} ОИ"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Min: (\d+) \| Gas: (\d+) \| Comp: (\d+)$"),
			Formatter = m => $"Мин: {m.Groups[1].Value} | Газ: {m.Groups[2].Value} | Комп: {m.Groups[3].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Fuel: (\d+)$"),
			Formatter = m => $"Топл: {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Vol: (\d+)/(\d+) \| M:(\d+) G:(\d+) C:(\d+) F:(\d+)$"),
			Formatter = m => $"Склад: {m.Groups[1].Value}/{m.Groups[2].Value} | М:{m.Groups[3].Value} Г:{m.Groups[4].Value} К:{m.Groups[5].Value} Т:{m.Groups[6].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Income: (.+)$"),
			Formatter = m => $"Доход: {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Cap: (\d+)$"),
			Formatter = m => $"Макс: {m.Groups[1].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Global Credits: (.+) Cr   \|   Fleet Cargo Comp: (\d+)   \|   No Replenishment Vessel \(Tender\) in fleet$"),
			Formatter = m => $"Кредиты: {m.Groups[1].Value} кр.  |  Комп. во флоте: {m.Groups[2].Value}  |  Нет судна снабжения"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Global Credits: (.+) Cr   \|   Fleet Cargo Comp: (\d+)   \|   Tender Online: (.+) \(Restores (\d+)/(\d+), Cap (\d+)%\)$"),
			Formatter = m => $"Кредиты: {m.Groups[1].Value} кр.  |  Комп. во флоте: {m.Groups[2].Value}  |  Тендер: {m.Groups[3].Value} (РК {m.Groups[4].Value}/{m.Groups[5].Value}, до {m.Groups[6].Value}%)"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Structure: (.+)   \|   Crew Lost: (\d+)   \|   Ship Restores: (\d+)/(\d+)(.*)   \|   Ammo Expended: (\d+)$"),
			Formatter = m => $"Прочность: {m.Groups[1].Value}  |  Потери экипажа: {m.Groups[2].Value}  |  РК корабля: {m.Groups[3].Value}/{m.Groups[4].Value}{m.Groups[5].Value.Replace("Tender Restores:", "РК тендера:")}  |  Расход БК: {m.Groups[6].Value}"
		},
		new PatternRule
		{
			Regex = new Regex(@"^Commander: (.+)   \|   Detachment \(\.fleet\): (.+)   \|   Sync: (.+)$"),
			Formatter = m =>
			{
				string cmd = m.Groups[1].Value == "Unassigned" ? "Не назначен" : m.Groups[1].Value;
				string det = m.Groups[2].Value == "Manual" ? "Вручную" : m.Groups[2].Value;
				string sync = m.Groups[3].Value
					.Replace("XML GUID Linked", "Привязан по GUID")
					.Replace("XML Unlinked (name fallback)", "Не привязан (по имени)");
				return $"Командир: {cmd}  |  Отряд (.fleet): {det}  |  Синхр.: {sync}";
			}
		},
		new PatternRule
		{
			Regex = new Regex(@"^(.+)  \[(.+)\]  —  Status: (.+)$"),
			Formatter = m =>
			{
				string st = m.Groups[3].Value
					.Replace("OPERATIONAL", "В СТРОЮ")
					.Replace("DAMAGED", "ПОВРЕЖДЁН")
					.Replace("ANNIHILATED", "УНИЧТОЖЕН")
					.Replace("WRECK", "ОБЛОМКИ")
					.Replace("TOWED", "НА БУКСИРЕ")
					.Replace("REPLENISHMENT TENDER", "СУДНО СНАБЖЕНИЯ")
					.Replace("[OFF-MAP]", "[ВНЕ КАРТЫ]");
				return $"{m.Groups[1].Value}  [{m.Groups[2].Value}]  —  Статус: {st}";
			}
		}
	};
}

public partial class WarRoomLocAgent : Node
{
	private float _pollTimer = 0f;
	private bool _dirty = true;
	private SceneTree _tree;

	public override void _Ready()
	{
		ProcessPriority = 100;
		WarRoomLoc.EnsureInitialized();
		WarRoomLoc.OnLanguageChanged += OnLangChanged;

		_tree = GetTree();
		if (_tree != null)
			_tree.NodeAdded += OnNodeAdded;

		CallDeferred(nameof(ApplyFullSweep));
	}

	public override void _ExitTree()
	{
		WarRoomLoc.OnLanguageChanged -= OnLangChanged;
		if (_tree != null && GodotObject.IsInstanceValid(_tree))
			_tree.NodeAdded -= OnNodeAdded;
	}

	private void OnNodeAdded(Node _)
	{
		if (WarRoomLoc.IsRussian)
			_dirty = true;
	}

	private void OnLangChanged()
	{
		ApplyFullSweep();
	}

	private void ApplyFullSweep()
	{
		_dirty = false;
		if (_tree?.Root != null)
			WarRoomLoc.TranslateTree(_tree.Root, includeHidden: true);
	}

	public override void _Process(double delta)
	{
		if (!WarRoomLoc.IsRussian) return;

		_pollTimer += (float)delta;
		if (!_dirty && _pollTimer < 0.04f) return;

		_dirty = false;
		_pollTimer = 0f;

		if (_tree?.Root != null)
			WarRoomLoc.TranslateTree(_tree.Root, includeHidden: false);
	}
}