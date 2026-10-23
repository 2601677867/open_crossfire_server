using System.Collections.Generic;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using Commons;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Util
{
    public class CMegaphone : CSingleton<CMegaphone>
    {
        private int m_nLastTick;
        private readonly Queue<PROTO_SPEAKER_NOTICE_CS> m_queueMegaphones = new Queue<PROTO_SPEAKER_NOTICE_CS>();

        public void AddSpeakerNotice(CMMUserContext cContext, ref PROTO_SPEAKER_NOTICE_CS tNotify)
        {
            for (var i = 0; i < MAX_MEGAPHONE_LENGTH - tNotify.wLen; i++)
            {
                tNotify.aszMsg[tNotify.wLen + i] = 0;
            }

            NativeUtil.strncpy(ref tNotify.aszSender, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tNotify.bNoFormat = false;
            tNotify.bSpecialUser = cContext.tStatInfo.bSpecialUser;

            var bBCastImmediately = m_queueMegaphones.Count == 0;
            m_queueMegaphones.Enqueue(tNotify);
            if (bBCastImmediately) Broadcast();
        }

        public void Broadcast()
        {
            if (m_queueMegaphones.Count == 0) return;

            var nDiff = NativeUtil.GetTickCount() - m_nLastTick;
            if (nDiff <= 9000) return;

            m_nLastTick = NativeUtil.GetTickCount();
            var tProtoMegaphone = m_queueMegaphones.Dequeue();

            if (tProtoMegaphone.eType == MEGAPHONETYPE.BIG_MEGAPHONE)
            {
                CMainServer.GetNetworkManager().BroadcastPacket(
                    PROTOCOL_CHATTING,
                    PROTOCOL_SPEAKER_NOTICE_SC,
                    tProtoMegaphone);
            }
            else if (tProtoMegaphone.eType == MEGAPHONETYPE.SMALL_MEGAPHONE)
            {
                CMainServer.GetNetworkManager().BCastChannelSend(-1,
                    tProtoMegaphone.nChannelNo,
                    PROTOCOL_CHATTING, PROTOCOL_SPEAKER_NOTICE_SC, 0,
                    tProtoMegaphone);
            }
        }
    }
}