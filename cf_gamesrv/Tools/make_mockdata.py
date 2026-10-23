#!/usr/bin/env python3
"""Writes the gamesrv MockData fixtures for the login -> lobby path."""
import base64, os, re

SRC = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(SRC), "MockData")
os.makedirs(OUT, exist_ok=True)

# A fixture is looked up by the E_GDBGW_DEFS member name, so every file stem has to be one.
with open(os.path.join(os.path.dirname(SRC), "Libs", "DBGWMGR", "GDBGWDefs.cs"),
          encoding="utf-8-sig", errors="replace") as f:
    ENUM_NAMES = set(re.findall(r"\b((?:QUERY|STORE|SP)[A-Z0-9_]*)\s*[=,]", f.read()))

NICK = base64.b64encode(b"QODERTEST").decode()
TODAY = "20261020"
NOW = "20261020120000"
PERMANENT = "30001231235959"

# Mirrors P_SZ, keep in sync with Libs/Network/Protocol/P_SZ.cs.
P_SZ_DRESS_PART = 7
P_SZ_DRESS_LAYER = 2
P_SZ_WEAPON_SLOTS = [1, 1, 1, 3]  # main / sub / knife / throw

# Item identities. CF_ITEM_INFO ships empty in the 1.0 bak, so the catalogue below is rebuilt from
# two other sources : US_V2305/ITEM.CSV (the 3.0 dump of the same item table) and the ITEM_ID /
# ITEM_CODE pairs of the 1.0 get logs. Their numbering agrees where it matters, the 1.0
# PCBItemInfo.ini advertises C0026 as id 2010002601 at index 133 and the 3.0 table has exactly that
# pair - so the low band (A00xx, B00xx, C00xx, D000x) is shared and both its id and its index can be
# copied. Items added later kept the same code but had their id renumbered (C0343 is 2010039501 in
# 1.0 and 2010035101 in 3.0), so for those only the 1.0 id is usable and the index is a guess.
#
# The index is not decoration : a backpack record puts "index - 2048" on the wire as its inven SRL
# (P_SZ.MAX_ITEM_10, the 1.0 item table cap at cf_gamesrv.exe 0x46486f), so a made up index makes
# the client look up a table entry that does not exist. CItemSystem.LoadAllItemInfo() places a row
# at m_aItems[ITEM_INDEX] and looks items up in a dictionary, so the values below are the real
# table positions and the holes between them are fine.
CHAR_ID = "1000000201"
CHAR_CODE = "A0002"
CHAR_INDEX = 1
# The three characters the 1.0 new user window sells, and the first real confirmation of the
# numbering : his client asked for iItem(0) / szItemID(1000000101), which is A0001 SWAT at
# ITEM_INDEX 0 in US_V2305/ITEM.CSV. So the low A00xx band of that file is the 1.0 table as is -
# id, index and SALE_TYPE G (a GP purchase, not cash) copy over ; only the price does not, 1.0
# charged 5000 GP where that file says 4000.
STARTERS = [
    ("A0001", "1000000101", 0, "SWAT"),
    (CHAR_CODE, CHAR_ID, CHAR_INDEX, "OMOH"),
    ("A0003", "1000000301", 2, "SAS"),
]
# The dress parts each of those three is sold with, read off the same file : the A000x rows list
# them in _DRESS1..7 and the B00xx rows they point at are in the shared low band too, so their
# ITEM_ID, ITEM_INDEX, category (H head / L pouch, SH helmet / TF face / SF gas mask / STL pouch)
# and 0 GP price copy over as they are.
STARTER_DRESS = [
    # owner code, DRESS column 1..7, code, id, item index, name, category1, category2
    ("A0001", 1, "B0001", "1010000101", 16, "SWAT Basic Helmet", "H", "SH"),
    ("A0001", 2, "B0002", "1010000201", 17, "SWAT Basic Face", "H", "TF"),
    ("A0001", 7, "B0013", "1010001301", 28, "SWAT Basic Pouch", "L", "STL"),
    ("A0002", 1, "B0003", "1010000301", 18, "OMOH Basic Helmet", "H", "SH"),
    ("A0002", 2, "B0004", "1010000401", 19, "OMOH Basic Face", "H", "TF"),
    ("A0002", 7, "B0014", "1010001401", 29, "OMOH Basic Pouch", "L", "STL"),
    ("A0003", 2, "B0006", "1010000601", 21, "SAS Basic Face", "H", "TF"),
    ("A0003", 3, "B0005", "1010000501", 20, "SAS Basic gas mask", "H", "SF"),
    ("A0003", 7, "B0036", "1010003601", 30, "SAS Basic Pouch", "L", "STL"),
]
KNIFE_CODE = "C0006"
WEAPONS = [
    # code, id, item index, category1 (M main / S sub / K knife / D throw), category2
    # 1.0 ids of the period items, taken from the get logs of the real test account. Their
    # ITEM_INDEX is the 3.0 table position because that is the only numbering left for content
    # 1.0 added later ; it does not matter, none of these rows go on the wire by default.
    ("C0112", "2010016401", 336, "D", "HE"),
    ("C0343", "2010039501", 955, "M", "M"),
    ("C0344", "2010039601", 956, "M", "SM"),
    ("C0345", "2010039701", 957, "M", "SM"),
    ("C0352", "2010040401", 964, "S", "P"),
    ("C0353", "2010040501", 965, "S", "P"),
    ("C0354", "2010040601", 966, "K", "K"),
    ("C0394", "2010044602", 1047, "S", "P"),
    # The initial equipment : id, index and category of these are all read out of
    # US_V2305/ITEM.CSV, whose numbering the 1.0 client shares (that file has C0026 = 2010002601
    # at index 133, exactly what the 1.0 PCBItemInfo.ini advertises). C0006 is P_SZ.g_szDefaultKnife.
    ("C0003", "2010000301", 105, "M", "SR"),    # M700
    (KNIFE_CODE, "2010000601", 108, "K", "K"),  # KNIFE, the free one every backpack gets
    ("C0007", "2010000701", 109, "D", "HE"),    # GRENADE
    ("C0025", "2010002501", 127, "M", "R"),     # M16
]
# Bag1..Bag4 are the permanent backpacks of the real table. Bag5/6/7 are 30 day rentals (indexes
# 1539/2276/2277, above the 1.0 item table), and 1.0 only ever granted the four permanent ones :
# the real account has exactly 4 CF_USER_SACK rows. Leaving them out of the catalogue also stops
# the auto fill loop, which skips a bag whose code GetInfoByCode() does not know.
SACKS = [
    ("D0001", "3010000101", 200),
    ("D0002", "3010000201", 201),
    ("D0003", "3010000301", 202),
    ("D0004", "3010000401", 203),
]
FUNCTIONS = [
    # code, id, item index, function1 (ITEM_PROPERTY) - all from the 1.0 get logs, none enabled.
    ("I0055", "9000002001", 254, "-"),
    ("I0168", "9000013403", 464, "-"),
    ("I0251", "9000021701", 606, "-"),
    ("I0298", "9000026401", 756, "-"),
    ("I0299", "9000026501", 776, "-"),
]
# The CF_USER_INVENTORY rows of the real 1.0 test account, same INVENTORY_SRL and ITEM_TYPE.
# Three changes : EFF_DATE is forced permanent (the originals expired in 2023 and the loader would
# report every one of them as expired while offline), the weapon gauge is topped up to
# MAX_ITEM_GAUGE so no equipped gun shows as broken, and SRL 11 (I0299) is left out because its
# real gauge is 0 and a 0 gauge function row is dropped anyway. C0006 is not here either : a knife
# row from the DB is ignored, GetInvenDataFromDBServerToSepQuery hands one to every backpack.
#
# The last column decides whether the row goes into the fixture. Right now nothing does : the
# account is the initial equipment of a 1.0 player - the character it bought first, the three
# backpacks and the free knife each of those gets - and no owned weapon or function item at all.
#
# Attested by the 1.0 database / client on this rig :
#   A0002 = 1000000201  CF_ITEM_GET_LOG_GAME_POINT row 1 of the real account : the first thing it
#                       ever did was buy the character for 5000 GP.
#   C0006 = 2010000601  string in client/Object.dll, and P_SZ.g_szDefaultKnifeCode.
#   D0003 = 3010000301  CF_ITEM_GET_LOG_CASH row, so the 301000NN01 shape of the bag ids is real.
#   RankWeaponInfo.ini (1.0 server config) lists 2010000302 / 2010000402 ... so the low band and
#   its 2 digit variant suffix are 1.0 too.
# The commented rows are everything else, bisect by dropping the leading # : the fixtures are read
# once at startup, so editing bin\Debug\MockData and restarting gamesrv is enough, no rebuild.
OWNED = [
    # code, inven SRL, ITEM_TYPE of the row, gauge, FUNCTION_USE, in the fixture
    ("C0003", 1, "W", 99999, "N", False),    # M700, M / SR
    ("C0025", 2, "W", 99999, "N", False),    # M16A1, M / R
    ("C0007", 3, "W", 99999, "N", False),    # grenade, D / HE
    ("C0007", 4, "W", 99999, "N", False),    # grenade, D / HE
    ("I0298", 5, "F", 10, "N", False),
    ("C0394", 12, "W", 99999, "N", False),
    ("C0112", 13, "W", 99999, "N", False),
    ("C0345", 14, "W", 99999, "N", False),
    ("C0353", 15, "W", 99999, "N", False),
    ("I0251", 16, "F", 99999, "N", False),
    ("C0343", 17, "W", 99999, "N", False),
    ("C0354", 18, "W", 99999, "N", False),
    ("C0344", 19, "W", 99999, "N", False),
    ("C0352", 20, "W", 99999, "N", False),
    ("I0168", 10005, "F", 9, "N", False),
    ("I0055", 10006, "F", 99999, "N", False),
]
# sack SRL -> main, sub, knife, throw x3 ; 0 lets the server fall back to the default knife.
# Empty means every backpack is loaded only with that free knife, which is the initial equipment.
# A knife row can not come from the inven table anyway : the loader skips ITEM_CODE C0006 there and
# makes one per bag with a virtual SRL (1.0 seeds that counter at 0x7ffffffffffffffe, 0x424e2d).
SACK_SLOTS = {}

# ---------------------------------------------------------------- login mega procedure
# STORE_PLAYER_GAME_LOGIN answers SP_GS_GAME_LOGIN: one row of OUT values, read by
# CBaseGameNetworkHandler.GetUserDataFromDBServer with 1 based column indexes.
COLS = {
    1:   ("NICK", NICK),
    2:   ("AUTHORITY", "N"),
    3:   ("HOLD_TYPE", "A"),
    # 50000 GP, not the 100000 I first invented : CF_ITEM_GET_LOG_GAME_POINT row 1 of the real test
    # account is its very first purchase, character A0002 for 5000 GP at level 0, GAME_POINT_BEF
    # 50000 / AFT 45000. That row prices the starter trio, which is why the catalogue charges 5000
    # and not the 4000 the 3.0 item table carries.
    4:   ("GAME_POINT", "50000"),
    5:   ("LEV", "1"),
    6:   ("EXP", "0"),
    11:  ("WIN_CNT", "10"),
    12:  ("LOSE_CNT", "5"),
    13:  ("DRAW_CNT", "0"),
    14:  ("ENEMY_KILL_CNT", "200"),
    15:  ("FRIEND_KILL_CNT", "0"),
    16:  ("HEADSHOT_KILL_CNT", "20"),
    17:  ("DEATH_CNT", "120"),
    18:  ("ESCAPE_CNT", "0"),
    # A 1.0 registration row carries "-" here while the account has no character, and that is the
    # whole new-user flow : BuyItemAutoEquip() adopts the character just bought only while
    # szDefaultCharId is "-", and GameNetworkHandler_Channel refuses CHCONNECT while it is "-", so
    # the client forces the purchase before it lets you into a channel. That path is proven now, so
    # the fixture hands the character over directly like an account that already bought one - put
    # "-" back here (and empty USERCHAR / USERSACK again) to get the buy window.
    61:  ("DEFAULT_CHAR_ITEM_ID", CHAR_ID),
    62:  ("MAIN_SACK_SRL", "0"),
    64:  ("KEY_UP", "17"),
    65:  ("KEY_DOWN", "31"),
    66:  ("KEY_LEFT", "30"),
    67:  ("KEY_RIGHT", "32"),
    68:  ("KEY_WALK", "2"),
    69:  ("KEY_DUCK", "14"),
    70:  ("KEY_JUMP", "5"),
    71:  ("KEY_FIRE", "1"),
    72:  ("KEY_WS_ACTION", "16"),
    73:  ("KEY_RELOAD", "19"),
    74:  ("KEY_DROP_EQUIP", "20"),
    75:  ("KEY_PREV_EQUIP", "21"),
    76:  ("KEY_ACTION", "7"),
    77:  ("KEY_VIEW_BAG", "34"),
    78:  ("KEY_EQUIP_1", "2"),
    79:  ("KEY_EQUIP_2", "3"),
    80:  ("KEY_EQUIP_3", "4"),
    81:  ("KEY_EQUIP_4", "5"),
    82:  ("KEY_EQUIP_5", "6"),
    83:  ("MOUSE_SENS", "50"),
    84:  ("REJECT_INVITATION", "N"),
    85:  ("REJECT_WHISPER", "N"),
    86:  ("REJECT_FRIEND_INVITATION", "0"),
    87:  ("CHAT_MACRO_1", ""),
    88:  ("CHAT_MACRO_2", ""),
    89:  ("CHAT_MACRO_3", ""),
    90:  ("CHAT_MACRO_4", ""),
    91:  ("KEY_RADIO_1", ""),
    92:  ("KEY_RADIO_2", ""),
    93:  ("KEY_RADIO_3", ""),
    94:  ("VIEW_TOOLTIP", "Y"),
    95:  ("GET_C4", "Y"),
    96:  ("VIEW_HINT_ON_GAME", "Y"),
    97:  ("MOUSE_REVERSE", "N"),
    98:  ("CROSS_STYLE", "0"),
    99:  ("CROSS_COLOR", "0"),
    100: ("OPTION_OUTPUT_TYPE", "0"),
    101: ("OPTION_OUTPUT_IN_CHAT", "0"),
    102: ("WAVE_REALITY", "1"),
    103: ("SHOW_BADGE", "1"),
    104: ("SHOW_KILLMARK", "1"),
    105: ("SHOW_CLAN_MEDAL", "0"),
    106: ("CHAT_DENY_UDATE", "0"),
    107: ("CONNECT_DENY_UDATE", "0"),
    108: ("LAST_PLAY_DATE", NOW),
    109: ("TODAY_EXP", "0"),
    110: ("TODAY_GAME_POINT", "0"),
    111: ("TODAY_PLAY", "0"),
    112: ("TODAY_KILL", "0"),
    113: ("TODAY_DEATH", "0"),
    114: ("TODAY_HEADSHOT", "0"),
    115: ("TODAY_WIN", "0"),
    116: ("TODAY_LOSE", "0"),
    117: ("TODAY_DRAW", "0"),
    118: ("GHOST_PLAY_COUNT", "0"),
    120: ("TUTORIAL_STEP", "0"),
    121: ("LEFT_HAND_VIEW", "N"),
    153: ("UCC_BACKGROUND_INDEX", "0"),
    154: ("UCC_TEXT_COLOR_INDEX", "0"),
    155: ("UCC_SPRAY_TEXT_1", ""),
    156: ("UCC_SPRAY_TEXT_2", ""),
    157: ("BADGE_MAIN_KIND", "0"),
    158: ("BADGE_MAIN_LEVEL", "0"),
    159: ("MEDAL_SNIPER_LEV", "0"),
    160: ("MEDAL_SNIPER_KILL", "0"),
    161: ("MEDAL_SNIPER_PISTOL_KILL", "0"),
    162: ("MEDAL_SNIPER_HEADSHOT", "0"),
    163: ("MEDAL_RUSH_LEV", "0"),
    164: ("MEDAL_RUSH_RM_KILL", "0"),
    165: ("MEDAL_RUSH_THROW_KILL", "0"),
    166: ("MEDAL_RUSH_RM_HEADSHOT", "0"),
    167: ("MEDAL_SCOUTING_LEV", "0"),
    168: ("MEDAL_SCOUTING_SSP_KILL", "0"),
    169: ("MEDAL_SCOUTING_DOUBLE_KILL", "0"),
    170: ("MEDAL_ELITE_LEV", "0"),
    171: ("MEDAL_SPECIAL_LEV", "0"),
    172: ("MEDAL_SPECIAL_KTP_KILL", "0"),
    173: ("MEDAL_SPECIAL_KN_HEADSHOT", "0"),
    199: ("FRIEND_POINT", "0"),
    200: ("MILEAGE_POINT", "0"),
    201: ("FEVER_LEVEL", "0"),
    202: ("FEVER_TIME", "0"),
    203: ("FEVER_END_DATETIME", "200001010000"),
    204: ("FEVER_END_TIME", "0"),
    205: ("FEVER_STEP", "0"),
    206: ("ATTENDANCE_DAY", "0"),
    207: ("ATTENDANCE_REWARDED", "0"),
    208: ("ATTENDANCE_WEEKEND_REWARDED", "0"),
    209: ("ATTENDANCE_LAST_DATE", TODAY),
    210: ("MILEAGE_LAST_RESET", TODAY),
    211: ("WEEKLY_WEAPON_LAST_RESET", NOW),
}
TOTAL = 211

COMMENTS = [
    "# STORE_PLAYER_GAME_LOGIN = SP_GS_GAME_LOGIN, one row of OUT values.",
    "# Column 1 is the first OUT parameter, exactly like the gDBGW result set.",
    "# Indexes no longer read by the 3.0 code are named c<index> and left empty.",
    "# The caller needs Result == 1, so keep #result=1.",
    "# NICK / macros / UCC spray text are Base64 of codepage 936 bytes.",
    "# ATTENDANCE_LAST_DATE, MILEAGE_LAST_RESET and WEEKLY_WEAPON_LAST_RESET are",
    "# yyyyMMdd(HHmmss); once they fall behind the server just resets those systems.",
]


def write(name, comments, header, rows, result, disabled=()):
    szEnum = name[:-4]
    assert szEnum in ENUM_NAMES, "not an E_GDBGW_DEFS member : " + szEnum
    with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="") as f:
        for line in comments:
            f.write(line + "\r\n")
        f.write("#result=%d\r\n" % result)
        f.write(",".join(header) + "\r\n")
        for row in rows:
            assert len(row) == len(header), "%s : row has %d values, header %d" % (name, len(row), len(header))
            f.write(",".join(row) + "\r\n")
        # commented rows go last so that the first non comment line stays the header
        for row in disabled:
            assert len(row) == len(header), "%s : row has %d values, header %d" % (name, len(row), len(header))
            f.write("#" + ",".join(row) + "\r\n")


header = [COLS[i][0] if i in COLS else "c%d" % i for i in range(1, TOTAL + 1)]
row = [COLS[i][1] if i in COLS else "" for i in range(1, TOTAL + 1)]
write("STORE_PLAYER_GAME_LOGIN.csv", COMMENTS, header, [row], 1)

# ---------------------------------------------------------------- fever table
write(
    "QUERY_SELECT_FEVER_INFO.csv",
    ["# CF_FEVER_INFO, 12 columns read by CFeverSystem.LoadFeverInfo.",
     "# FEVER_LEVEL must be 0..2 (P_SZ.MAX_FEVER_LEVEL), DATE_PART 0..6."],
    ["FEVER_LEVEL", "POINT_GUAGE", "POINT_NORMAL", "POINT_FEVER", "FEVER_MINUTE",
     "REWARD_GUAGE_1", "REWARD_GUAGE_2", "BONUS_GP_PERCENT", "BONUS_EP_PERCENT",
     "BONUS_AP_PERCENT", "REWARD_MP_COUNT", "DATE_PART"],
    [[str(lev), str(20000 + lev * 10000), "100", "200", str(30 + lev * 30),
      "1000", "2000", "0", str(5 * lev), str(5 * lev), "100", str(day)]
     for lev in range(3) for day in range(7)],
    0)

write(
    "QUERY_SELECT_FEVER_REWARD_INFO.csv",
    ["# CF_FEVER_REWARD, 5 columns read by CFeverSystem.LoadFeverRewardInfo.",
     "# REWARD_STEP is 1 based in the table, the code stores it at step-1 (0..2).",
     "# REWARD_TYPE is MM_PK.FEVERREWARDTYPE : 0 NONE, 1 ITEM, 2 GAUGE, 3 FP, 4 MP.",
     "# REWARD_VALUE is converted with Int64.Parse, so it has to be a number.",
     "# One 100% reward per level and step."],
    ["FEVER_LEVEL", "REWARD_STEP", "REWARD_PERCENT", "REWARD_TYPE", "REWARD_VALUE"],
    [[str(lev), str(step), "100", "4", str(1000 * step)]
     for lev in range(3) for step in range(1, 4)],
    0)

write(
    "QUERY_SELECT_ATTENDANCE_REWARD_INFO.csv",
    ["# CF_ATTENDANCE_REWARD, 3 columns read by CAttendanceSystem.LoadAttendanceRewardInfo.",
     "# DAY 1..7 (MAX_ATTENDANCE_DAY) and -1 for the weekend bonus, REWARD_TYPE :",
     "# 1 GP, 2 FEVER gauge, 5 MP. An empty table aborts the server start."],
    ["DAY", "REWARD_TYPE", "REWARD_VALUE"],
    [[str(day), "1", str(1000 * day)] for day in range(1, 8)] + [["-1", "5", "5000"]],
    0)

# ---------------------------------------------------------------- lobby reads that may stay empty
write(
    "QUERY_SELECT_USER_NICK_AUTHORITY.csv",
    ["# First DB read of PROTOCOL_MMCONNECT (MMCONNECT.ProcessPacket).",
     "# The connect is refused with MMCONNECT_UNKNOWNERROR when this returns no row.",
     "# 1 : name, 2 : level byte. The login procedure overwrites both afterwards."],
    ["NICK", "LEV", "AUTHORITY"],
    [["QODERTEST", "1", "N"]],
    0)

# ---------------------------------------------------------------- item catalogue
# CItemSystem.LoadAllItemInfo reads the columns in the order the 3.0 stored procedure
# returns them, which is NOT the physical order of the 1.0 CF_ITEM_INFO table.
ITEM_HEADER = (
    ["ITEM_INDEX", "ITEM_ID", "ITEM_CODE", "NAME"] + ["c%d" % i for i in range(5, 11)] +
    ["ITEM_TYPE", "ITEM_CATEGORY1", "ITEM_CATEGORY2", "SALE_PLACE", "SALE_TYPE",
     "SALEINFO_ID", "PRICE", "CHAR_ITEM_ID", "USE_TYPE1", "USE_EFFECT1", "USE_TYPE2",
     "USE_EFFECT2", "USE_TYPE3", "USE_EFFECT3", "USE_TYPE4", "USE_EFFECT4", "USING_YN",
     "GIFT_YN", "REPAIR_YN", "GET_LIMIT_LEV", "SHORT_DESCR", "LONG_DESCR"] +
    ["FUNCTION%d" % i for i in range(1, 6)] +
    ["DRESS%d" % i for i in range(1, 8)] + ["c%d" % i for i in range(45, 49)] +
    ["REG_DATE", "ITEM_DEFAULT_POSITION", "USE_TYPE5", "REPAIR_RATE", "FUNCTION6",
     "TEAM_EFFECT", "SET_DRESS_ID", "DELETE_YN"])
assert len(ITEM_HEADER) == 56, len(ITEM_HEADER)


def item_row(nIndex, szItemId, szItemCode, szName, szType, szCat1="0", szCat2="0",
             szSalePlace="-", szSaleType="-", nPrice=0, szFunc1="-",
             szCharItemId="-", aDress=None):
    aRow = [""] * 56
    aRow[0], aRow[1], aRow[2], aRow[3] = str(nIndex), szItemId, szItemCode, szName
    aRow[10], aRow[11], aRow[12] = szType, szCat1, szCat2
    # 18 : CHAR_ITEM_ID, the character a dress part belongs to. CCharItem::PutOnDress refuses any
    # part whose owner is neither "-" nor the character it is being put on.
    aRow[13], aRow[14], aRow[15], aRow[16], aRow[17] = szSalePlace, szSaleType, "0", str(nPrice), szCharItemId
    # USE_TYPE1 E = no period, USE_TYPE2 N = no bonus GP, USE_EFFECT3 = stack count
    aRow[18], aRow[19] = "E", "0"
    aRow[20], aRow[21] = "N", "0"
    aRow[22], aRow[23] = "-", "0"
    aRow[24], aRow[25] = "-", "0"
    aRow[26], aRow[27], aRow[28], aRow[29] = "N", "N", "N", "0"
    aRow[30], aRow[31] = szName, szName
    for i in range(5):
        aRow[32 + i] = szFunc1
    for i in range(7):
        # 38..44 : DRESS1..7, the ITEM_IDs of the dress parts a character comes with.
        aRow[37 + i] = "-" if aDress is None else aDress[i]
    aRow[48] = NOW
    # 50 : weapon buy list position, -1 keeps the item out of it.
    # 51 : USE_TYPE5, anything but A means the item is not a period (auto equip) sale.
    aRow[49], aRow[50], aRow[51], aRow[52], aRow[53], aRow[54], aRow[55] = "-1", "M", "100", "-", "0", "0", "N"
    return aRow


def starter_dress(szOwnerCode):
    aDress = ["-"] * 7
    for szChar, nColumn, szCode, szId, nIndex, szName, szCat1, szCat2 in STARTER_DRESS:
        if szChar == szOwnerCode:
            aDress[nColumn - 1] = szId
    return aDress


# ITEM_INDEX is the slot of CItemSystem.m_aItems ; the real table position, holes included.
aItemRows = []
for szCode, szId, nIndex, szName in STARTERS:
    # SALE_TYPE G keeps it a GP purchase (only M / F / C make an item mileage, friend point or
    # cash), USE_TYPE1 E keeps the bought character permanent. 5000 is what 1.0 actually charged
    # (CF_ITEM_GET_LOG_GAME_POINT row 1 : A0002, PRICE 5000) - the 3.0 item table has the repriced
    # 4000, and the client's own shop window subtracts its own 5000 from the balance it shows.
    aItemRows.append(item_row(nIndex, szId, szCode, szName, "C",
                              szSalePlace="C", szSaleType="G", nPrice=5000,
                              aDress=starter_dress(szCode)))
# The default dress parts of those three characters. A character row without them still buys and
# still costs its 4000 GP, but the client receives it with every dress slot empty, and
# CItemSystem.LoadAllItemInfo() only registers m_aCharacters[] entries for the parts it can
# resolve by ITEM_ID, so the parts have to be catalogue rows too. Free, owned by their character,
# and permanent like the character they belong to.
for szChar, nColumn, szCode, szId, nIndex, szName, szCat1, szCat2 in STARTER_DRESS:
    szOwnerId = [s[1] for s in STARTERS if s[0] == szChar][0]
    aItemRows.append(item_row(nIndex, szId, szCode, szName, "D", szCat1, szCat2,
                              szSalePlace="C", szSaleType="G", nPrice=0, szCharItemId=szOwnerId))
for szCode, szId, nIndex, szCat1, szCat2 in WEAPONS:
    # the default knife is not sellable, it comes free with every backpack
    bShop = szCode != KNIFE_CODE
    aItemRows.append(item_row(nIndex, szId, szCode, "MOCK WEAPON " + szCode, "W", szCat1, szCat2,
                              szSalePlace="C" if bShop else "-",
                              szSaleType="C" if bShop else "-", nPrice=1000 if bShop else 0))
for szCode, szId, nIndex in SACKS:
    aItemRows.append(item_row(nIndex, szId, szCode, "MOCK BACKPACK " + szCode, "S",
                              szSalePlace="C", szSaleType="C", nPrice=1000))
for szCode, szId, nIndex, szFunc in FUNCTIONS:
    aItemRows.append(item_row(nIndex, szId, szCode, "MOCK ITEM " + szCode, "F",
                              "0", "0", szSalePlace="C", szSaleType="C", nPrice=1000, szFunc1=szFunc))
aIndex = [int(r[0]) for r in aItemRows]
assert len(set(aIndex)) == len(aIndex), "two catalogue rows share an ITEM_INDEX"
assert all(0 <= i < 7168 for i in aIndex), "ITEM_INDEX has to be a slot of m_aItems"
# An owned code missing from the catalogue makes the loader break out of the loop in silence.
assert {t[0] for t in OWNED} <= {r[2] for r in aItemRows}, "owned code not in the catalogue"
assert set(x for y in SACK_SLOTS.values() for x in y) - {0} <= \
    {t[1] for t in OWNED if t[5]}, "a sack slot points at an enabled inven row that does not exist"

write(
    "QUERY_SELECT_ITEM_INFO.csv",
    ["# Item catalogue, 56 columns in the order CItemSystem.LoadAllItemInfo reads them.",
     "# The 1.0 bak ships CF_ITEM_INFO empty, so every ITEM_ID / ITEM_CODE / ITEM_INDEX triple is",
     "# copied out of US_V2305/ITEM.CSV, whose low band the 1.0 client shares (C0026 = 2010002601 at",
     "# index 133 in both it and the 1.0 PCBItemInfo.ini). Only items 1.0 added later are numbered",
     "# by guess, and none of those are enabled. A backpack is keyed on index - 2048 on the wire.",
     "# ITEM_ID (2) has to be numeric : ItemSystem.AddItem long.Parse()s it.",
     "# A character row needs its own id in the user character table, see QUERY_SELECT_USERCHAR.",
     "# ITEM_TYPE (11) : C character, W weapon, D dress, S backpack, F function, P package.",
     "# USE_TYPE1 E keeps the item permanent. DRESS1-7 (38-44) are the ITEM_IDs a character is sold",
     "# with, and each of those has to be a type D row of its own here : LoadAllItemInfo sorts a",
     "# character's parts by the dress row's ITEM_CATEGORY2 and registers m_aCharacters[] from them,",
     "# so parts it cannot resolve leave the character with an empty helmet/face/pouch slot."],
    ITEM_HEADER,
    aItemRows,
    0)

# ---------------------------------------------------------------- owned items of the test account
nDressSlots = P_SZ_DRESS_PART * P_SZ_DRESS_LAYER
def inven_row(szCode, lSrl, szType, nGauge, szFuncUse, _bOn):
    return [str(lSrl), szType, szCode, "", PERMANENT, str(nGauge), "", szFuncUse, NOW, "-", "-1"]

write(
    "QUERY_SELECT_USERINVEN_NOTINPCB.csv",
    ["# Owned items, 11 columns, the USN and two dates are passed as parameters.",
     "# CBaseGameNetworkHandler_Inven.GetInvenDataFromDBServerToSepQuery reads :",
     "# 1 INVEN_SRL, 2 ITEM_TYPE(W/D/F/C), 3 ITEM_CODE, 5 EFF_DATE, 6 GAUGE,",
     "# 8 FUNCTION_USE(Y/N), 9 REG_DATE, 10 CHAR_ITEM_ID, 11 weapon buy list index.",
     "# Only the code has to exist in the catalogue, these rows carry no ITEM_ID - the server",
     "# looks the ITEM_ID up in QUERY_SELECT_ITEM_INFO and puts that pair on the wire.",
     "# The gauge of a function item has to stay > 0 or the row is dropped.",
     "# Every row of the real account is commented out below, so the warehouse is the initial one :",
     "# the character of QUERY_SELECT_USERCHAR, the three bags of QUERY_SELECT_USERSACK, the free",
     "# knife each bag gets from the server and the dress parts that character is sold with.",
     "# Drop a # to hand back one item, then restart gamesrv."],
    ["INVEN_SRL", "ITEM_TYPE", "ITEM_CODE", "c4", "EFF_DATE", "GAUGE", "c7",
     "FUNCTION_USE", "REG_DATE", "CHAR_ITEM_ID", "BUYLIST_INDEX"],
    [inven_row(*t) for t in OWNED if t[5]],
    0,
    [inven_row(*t) for t in OWNED if not t[5]])

write(
    "QUERY_SELECT_USERCHAR.csv",
    ["# Owned characters, 3 + %d columns." % nDressSlots,
     "# 1 : ITEM_ID of a type C row in QUERY_SELECT_ITEM_INFO, a missing row there is fatal",
     "#     (GetInfoByID() returns null and the next line dereferences it).",
     "# 3 : EFF_DATE, 30001231235959 means permanent (CCharItem.IsPeriodCharacter).",
     "# 4..: default dress inven SRLs, 7 parts x 2 layers, 0 = none. Zero is authentic : the 1.0",
     "#      bak's CF_CHAR_ITEM_INFO - where those SRLs come from - is empty, and the real account",
     "#      owns no type D rows either. It does not leave the character undressed, because the",
     "#      loader re-injects the parts listed in the catalogue DRESS1-7 with virtual SRLs (see",
     "#      GetInvenDataFromDBServerToSepQuery), which is also what the buy path produces.",
     "# This account owns the OMOH character, which is what CF_ITEM_GET_LOG_GAME_POINT row 1 of the",
     "# real test account bought first. With no row here the client reads the empty warehouse as a",
     "# new user and forces the character buy window instead (1.0 itself also flags that with",
     "# MMCONNECT_NOSUCH_CHARACTER, but sending that result made the 1.0 client drop the connection,",
     "# so the lobby answer stays SUCCESS and only the data is new-user). Comment this row out -",
     "# and the bags in QUERY_SELECT_USERSACK - to go back through that window."],
    ["CHAR_ITEM_ID", "c2", "EFF_DATE"] + ["DRESS%d_%d" % (i // 2 + 1, i % 2 + 1) for i in range(nDressSlots)],
    [[CHAR_ID, "", PERMANENT] + ["0"] * nDressSlots],
    0,
    [])

nWeaponSlots = sum(P_SZ_WEAPON_SLOTS)
# The bags a fresh account owns : 1, 2, 3 (SACK_SRL 0..2 = D0001..D0003). D0004 is the 4th bag the
# real test account ended up with and stays commented - its row is here so the loader, which walks
# the SACKS table, still finds a code for it if it is ever handed out.
N_INITIAL_SACKS = 3
aSackRows = []
for i in range(len(SACKS)):
    aSlots = [str(n) for n in SACK_SLOTS.get(i, [0] * nWeaponSlots)]
    aSackRows.append([str(i), "", NOW, PERMANENT, ""] + aSlots + [NOW, "00000000000000"])

write(
    "QUERY_SELECT_USERSACK.csv",
    ["# Backpacks, 5 + %d weapon slots + 2 columns, one row per bag the account owns." % nWeaponSlots,
     "# 1 : SACK_SRL, 0..6, MAIN_SACK_SRL of the login row points here.",
     "# 3 / 4 : effect start and end date as yyyyMMddHHmmss.",
     "# 6..: inven SRL of the equipped weapon, order is main, sub, knife, throw x3 ;",
     "#      0 lets the server add its free default knife to that slot.",
     "# 12 : REG_DATE, 13 : EXPIRED_CHECK_DATE.",
     "# The item code is derived from the SRL (SACK_SRL 0 = D0001) and looked up in the catalogue,",
     "# so there are only the 4 permanent rows of that table here. Handing back a 5th bag would",
     "# make the loader stop at the missing code, so the disabled set stays at the four bags.",
     "# The wire SRL of a bag is its catalogue index minus 2048, see P_SZ.MAX_ITEM_10.",
     "# The first three bags (1, 2, 3) are enabled - that is what a 1.0 account owns from the",
     "# start, and the auto fill loop below them only reaches for index 4 and up, so nothing else",
     "# appears. D0004, the 4th bag the real test account ended up with, stays commented. With no",
     "# slot filled in SACK_SLOTS every bag carries only the free default knife C0006, which is the",
     "# initial equipment. Empty this table (and USERCHAR) to get the new-user buy window back.",
     "# Drop a # to hand back one more bag, then restart gamesrv - no rebuild."],
    ["SACK_SRL", "c2", "EFF_START_DATE", "EFF_END_DATE", "c5"] +
    ["SLOT%d" % (i + 1) for i in range(nWeaponSlots)] + ["REG_DATE", "EXPIRED_CHECK_DATE"],
    aSackRows[:N_INITIAL_SACKS],
    0,
    aSackRows[N_INITIAL_SACKS:])

write(
    "QUERY_SELECT_EXPIRED_ITEM_INVEN.csv",
    ["# Items that expired while the user was offline, 2 columns, empty is valid."],
    ["INVEN_SRL", "ITEM_CODE"],
    [],
    0)

write(
    "QUERY_SELECT_EXPIRED_CHARACTER.csv",
    ["# Characters that expired while the user was offline, 1 + 14 columns, empty is valid."],
    ["CHAR_ITEM_ID"] + ["DRESS%d_%d" % (i // 2 + 1, i % 2 + 1) for i in range(P_SZ_DRESS_PART * P_SZ_DRESS_LAYER)],
    [],
    0)

write(
    "QUERY_LOAD_USER_VIP_INFO.csv",
    ["# Read by GetUserVIPDataFromDBServer : VIP level, expire date, green community state.",
     "# No row keeps the account a normal player ; column 2 is DateTime.Parse()d, so a row",
     "# has to carry a real date."],
    ["VIP_LEVEL", "VIP_EXPIRE_DATE", "GREEN_COMMUNITY_STATUS"],
    [],
    0)

write(
    "QUERY_LOAD_USER_COUPON_EVENT.csv",
    ["# Coupon events the account already claimed, column 1 is the coupon SRL."],
    ["COUPON_SRL"],
    [],
    0)

write(
    "QUERY_CLAN_CHAT_OPTION_LOAD.csv",
    ["# Queried from the guild DB right after the login procedure, 4 Y/N columns.",
     "# Missing rows are fine, the server then defaults every clan chat channel to Y."],
    ["ALL_CHAT", "STEP_CHAT", "BOSS_CHAT", "UNIT_CHAT"],
    [],
    0)

# ---------------------------------------------------------------- the buy path
# STORE_BUY_*_ITEM answers the insert of a purchased item, and the caller uses the procedure
# return value as the new INVEN_SRL : any Result >= 0 is a success, Result < 0 is mapped by
# ParseBuyItemResult() to a BUYITEM_ failure. A character does not use the returned SRL -
# GetDefaultDressInvenSrl() replaces it with 0 - so one shared row is enough here.
# Without this file the mock still answers Result 0 (GDBGWMock.Build() defaults to it) and the buy
# succeeds, but the console then gets a one-time missing-fixture warning for every first buy.
write(
    "STORE_BUY_GP_ITEM.csv",
    ["# Write procedure : the callers only look at Result, 1 means the DB accepted it."],
    ["RESULT"],
    [["1"]],
    1)

# ---------------------------------------------------------------- writes reported as successful
# Every one of these is reached from the lobby, and the callers compare Result against 1.
# Without a fixture the mock answers Result 0, so the client would show a save failure.
# QUERY_MM_UPDATE_MIN_CU is the CU report the login-mgmt timer sends every 17 ticks; nobody reads
# its result, but without a fixture the console fills with 【MOCK】 lines while the server idles.
WRITE_QUERIES = [
    "QUERY_MM_UPDATE_MIN_CU",
    "QUERY_UPDATE_USER_GREEN_COMMUNITY_STATUS",
    "QUERY_UPDATE_ITEM_FUNCTIONAL_USE",
    "QUERY_UPDATE_SACK_EXPIRED",
    "QUERY_UPDATE_WEEKLY_ITEM_FUNCTIONAL_USE",
    "QUERY_UPDATE_MAIN_CHARACTER",
    "QUERY_UPDATE_FUNCTION_ITEM_SETTING",
    "QUERY_UPDATE_USER_GP_AND_LEVEL",
    "QUERY_INSERT_FEVER_GAUGE_LOG",
    "QUERY_INSERT_FEVER_REWARD_LOG",
    "QUERY_SET_MAIN_CHAR",
    "STORE_AI_ITEM_NOTIFY",
    "STORE_USER_CHARACTER_EXPIRED",
    "STORE_USER_INVENTORY_EXPIRED",
    "STORE_USER_SACK_EXPIRED",
    "STORE_CLAN_CHAT_OPTION_SAVE",
    "STORE_SAVE_USER_KEYSETTING",
    "STORE_UPDATE_PLAYER_COLOR",
    "STORE_UPDATE_USER_UCC_SPRAY",
    "STORE_WISH_ITEM_DETAIL",
    "STORE_WISH_ITEM_UPDATE",
    "STORE_SET_USER_ATTENDANCE_INFO",
    "STORE_SET_USER_FEVER_INFO",
    "STORE_UPDATE_USER_MEDAL",
    "STORE_USER_STORAGE_INSERT",
    "STORE_USE_ITEM",
]

for szName in WRITE_QUERIES:
    write(
        szName + ".csv",
        ["# Write procedure : the callers only look at Result, 1 means the DB accepted it."],
        ["RESULT"],
        [["1"]],
        1)

print("wrote", len(os.listdir(OUT)), "fixtures to", OUT)
